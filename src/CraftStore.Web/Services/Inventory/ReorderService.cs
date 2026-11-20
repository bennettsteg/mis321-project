using CraftStore.Web.Data;
using CraftStore.Web.Models;
using Microsoft.EntityFrameworkCore;

namespace CraftStore.Web.Services.Inventory;

public enum ReorderOutcome
{
    Done,
    ProductNotFound,
    ReorderNotFound,

    /// <summary>Create: the Product already has a Pending Reorder.</summary>
    AlreadyPending,

    /// <summary>Receive / Cancel: the Reorder was already Received or Cancelled (perhaps a moment ago, by someone else).</summary>
    NotPending,

    InvalidQuantity
}

/// <summary>The outcome, plus the Product the Reorder belongs to (so the caller can return its fresh state).</summary>
public record ReorderResult(ReorderOutcome Outcome, int? ProductId = null);

/// <summary>
/// Reorders (Manager only): request a restock, mark it Received (adds the quantity to stock) or Cancel it (stock
/// untouched). At most one Pending Reorder per Product. See GLOSSARY.md (Reorder).
/// </summary>
public interface IReorderService
{
    Task<ReorderResult> CreateAsync(int productId, int quantity, string staffEmail);
    Task<ReorderResult> ReceiveAsync(int reorderId, string staffEmail);
    Task<ReorderResult> CancelAsync(int reorderId, string staffEmail);
}

public class ReorderService(CraftStoreDbContext db, TimeProvider clock, ILogger<ReorderService> logger) : IReorderService
{
    public const int MaxQuantity = 10_000;

    /// <summary>
    /// The quantity the Reorder form starts with: enough to bring stock up to four times the Low Stock threshold
    /// (20 units today), and never less than twice the threshold, so even a well-stocked Product gets a useful number.
    /// </summary>
    public static int SuggestedQuantity(int stockQuantity) =>
        Math.Max(LowStock.Threshold * 4 - Math.Max(stockQuantity, 0), LowStock.Threshold * 2);

    public async Task<ReorderResult> CreateAsync(int productId, int quantity, string staffEmail)
    {
        if (quantity is < 1 or > MaxQuantity)
            return new(ReorderOutcome.InvalidQuantity, productId);
        if (!await db.Products.AnyAsync(p => p.Id == productId))
            return new(ReorderOutcome.ProductNotFound);
        if (await db.Reorders.AnyAsync(r => r.ProductId == productId && r.Status == ReorderStatus.Pending))
            return new(ReorderOutcome.AlreadyPending, productId);

        db.Reorders.Add(new Reorder
        {
            ProductId = productId,
            Quantity = quantity,
            Status = ReorderStatus.Pending,
            CreatedAtUtc = clock.GetUtcNow().UtcDateTime,
            CreatedByEmail = staffEmail
        });

        try
        {
            await db.SaveChangesAsync();
        }
        catch (DbUpdateException)
        {
            // Two Managers clicked Reorder at the same moment: both passed the check above, and the database's unique
            // index on PendingProductId refused the second insert.
            db.ChangeTracker.Clear();
            return new(ReorderOutcome.AlreadyPending, productId);
        }

        logger.LogInformation("Reorder of {Quantity} units requested for Product {ProductId} by {StaffEmail}", quantity, productId, staffEmail);
        return new(ReorderOutcome.Done, productId);
    }

    public async Task<ReorderResult> ReceiveAsync(int reorderId, string staffEmail)
    {
        var reorder = await db.Reorders.AsNoTracking()
            .Where(r => r.Id == reorderId)
            .Select(r => new { r.ProductId, r.Quantity, r.Status })
            .SingleOrDefaultAsync();
        if (reorder is null)
            return new(ReorderOutcome.ReorderNotFound);
        if (reorder.Status != ReorderStatus.Pending)
            return new(ReorderOutcome.NotPending, reorder.ProductId);

        var now = clock.GetUtcNow().UtcDateTime;
        var received = db.Database.IsRelational()
            ? await ReceiveAtomicallyAsync(reorderId, reorder.ProductId, reorder.Quantity, now, staffEmail)
            : await ReceiveTrackedAsync(reorderId, now, staffEmail);
        if (!received)
            return new(ReorderOutcome.NotPending, reorder.ProductId);

        logger.LogInformation("Reorder {ReorderId} received by {StaffEmail}: {Quantity} units added to Product {ProductId}",
            reorderId, staffEmail, reorder.Quantity, reorder.ProductId);
        return new(ReorderOutcome.Done, reorder.ProductId);
    }

    /// <summary>
    /// The real path (MySQL). One transaction: claim the Reorder (Pending -> Received, only if still Pending, so a
    /// double click can't add the stock twice), then a single <c>StockQuantity = StockQuantity + n</c> UPDATE. Nothing
    /// reads stock first, so a sale saved at the same moment is never overwritten.
    /// </summary>
    private async Task<bool> ReceiveAtomicallyAsync(int reorderId, int productId, int quantity, DateTime now, string staffEmail)
    {
        await using var transaction = await db.Database.BeginTransactionAsync();

        var claimed = await db.Reorders
            .Where(r => r.Id == reorderId && r.Status == ReorderStatus.Pending)
            .ExecuteUpdateAsync(set => set
                .SetProperty(r => r.Status, ReorderStatus.Received)
                .SetProperty(r => r.ResolvedAtUtc, now)
                .SetProperty(r => r.ResolvedByEmail, staffEmail));
        if (claimed == 0)
            return false;   // disposing the transaction rolls it back

        await db.Products
            .Where(p => p.Id == productId)
            .ExecuteUpdateAsync(set => set.SetProperty(p => p.StockQuantity, p => p.StockQuantity + quantity));

        await transaction.CommitAsync();
        return true;
    }

    /// <summary>
    /// Fallback for the non-relational InMemory provider the HTTP tests use, which has no ExecuteUpdate. Same guarantee
    /// by other means: StockQuantity and Reorder.Status are concurrency tokens, so a sale saved in between makes this
    /// save fail and it retries from a fresh read, rather than writing a stale total.
    /// </summary>
    private async Task<bool> ReceiveTrackedAsync(int reorderId, DateTime now, string staffEmail)
    {
        for (var attempt = 1; attempt <= 5; attempt++)
        {
            var reorder = await db.Reorders.Include(r => r.Product).SingleAsync(r => r.Id == reorderId);
            if (reorder.Status != ReorderStatus.Pending)
                return false;

            reorder.Status = ReorderStatus.Received;
            reorder.ResolvedAtUtc = now;
            reorder.ResolvedByEmail = staffEmail;
            reorder.Product!.StockQuantity += reorder.Quantity;
            try
            {
                await db.SaveChangesAsync();
                return true;
            }
            catch (DbUpdateConcurrencyException)
            {
                db.ChangeTracker.Clear();
            }
        }
        return false;
    }

    public async Task<ReorderResult> CancelAsync(int reorderId, string staffEmail)
    {
        var reorder = await db.Reorders.SingleOrDefaultAsync(r => r.Id == reorderId);
        if (reorder is null)
            return new(ReorderOutcome.ReorderNotFound);
        if (reorder.Status != ReorderStatus.Pending)
            return new(ReorderOutcome.NotPending, reorder.ProductId);

        reorder.Status = ReorderStatus.Cancelled;
        reorder.ResolvedAtUtc = clock.GetUtcNow().UtcDateTime;
        reorder.ResolvedByEmail = staffEmail;
        try
        {
            await db.SaveChangesAsync();   // Status is a concurrency token: fails if it was received meanwhile
        }
        catch (DbUpdateConcurrencyException)
        {
            db.ChangeTracker.Clear();
            return new(ReorderOutcome.NotPending, reorder.ProductId);
        }

        logger.LogInformation("Reorder {ReorderId} for Product {ProductId} cancelled by {StaffEmail}", reorderId, reorder.ProductId, staffEmail);
        return new(ReorderOutcome.Done, reorder.ProductId);
    }
}

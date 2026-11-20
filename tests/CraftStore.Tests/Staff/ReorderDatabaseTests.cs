using CraftStore.Web.Data;
using CraftStore.Web.Models;
using CraftStore.Web.Services.Inventory;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;

namespace CraftStore.Tests;

/// <summary>
/// Ticket #31's database guarantees, on SQLite in memory rather than the InMemory provider (like CheckoutAtomicityTests):
/// only a real relational database has the unique index behind "one Pending Reorder per Product", transactions, and
/// the single <c>StockQuantity = StockQuantity + n</c> UPDATE that Mark received uses on MySQL.
/// </summary>
public sealed class ReorderDatabaseTests : IDisposable
{
    private const int PaintId = 1;
    private const int StartingStock = 24;

    private readonly SqliteConnection _connection = new("DataSource=:memory:");

    public ReorderDatabaseTests()
    {
        _connection.Open();
        using var db = NewContext();
        db.Database.EnsureCreated();
        db.Products.Add(new Product
        {
            Id = PaintId, Name = "Acrylic Paint Set", Price = 12.99m, CategoryId = 1, Aisle = "Aisle 5",
            StockQuantity = StartingStock, Description = "Test product.", Brand = "Test Brand"
        });
        db.SaveChanges();
    }

    public void Dispose() => _connection.Dispose();

    private CraftStoreDbContext NewContext() =>
        new(new DbContextOptionsBuilder<CraftStoreDbContext>().UseSqlite(_connection).Options);

    private static ReorderService Service(CraftStoreDbContext db) =>
        new(db, TimeProvider.System, NullLogger<ReorderService>.Instance);

    private static Reorder NewReorder(ReorderStatus status, int quantity = 10) => new()
    {
        ProductId = PaintId, Quantity = quantity, Status = status, CreatedAtUtc = DateTime.UtcNow, CreatedByEmail = "manager@craftstore.test"
    };

    private async Task<int> StockAsync()
    {
        await using var db = NewContext();
        return await db.Products.Where(p => p.Id == PaintId).Select(p => p.StockQuantity).SingleAsync();
    }

    private async Task<int> PendingReorderIdAsync(int quantity)
    {
        await using var db = NewContext();
        Assert.Equal(ReorderOutcome.Done, (await Service(db).CreateAsync(PaintId, quantity, "manager@craftstore.test")).Outcome);
        return await db.Reorders.Where(r => r.Status == ReorderStatus.Pending).Select(r => r.Id).SingleAsync();
    }

    [Fact]
    public async Task TheDatabaseItselfRefusesASecondPendingReorderForAProduct()
    {
        await using (var db = NewContext())
        {
            db.Reorders.Add(NewReorder(ReorderStatus.Pending));
            await db.SaveChangesAsync();
        }

        // Straight to the database, past ReorderService's own check.
        await using var other = NewContext();
        other.Reorders.Add(NewReorder(ReorderStatus.Pending));

        await Assert.ThrowsAsync<DbUpdateException>(() => other.SaveChangesAsync());
    }

    [Fact]
    public async Task ResolvedReordersDoNotCountAgainstTheOnePendingRule()
    {
        await using var db = NewContext();
        db.Reorders.AddRange(
            NewReorder(ReorderStatus.Received), NewReorder(ReorderStatus.Received),
            NewReorder(ReorderStatus.Cancelled), NewReorder(ReorderStatus.Pending));

        await db.SaveChangesAsync();

        Assert.Equal(4, await db.Reorders.CountAsync());
    }

    [Fact]
    public async Task Create_WhenTheDatabaseRefusesTheInsert_ReportsAlreadyPending()
    {
        // The race: another Manager's Pending Reorder lands after this request's "is one pending?" check.
        await using var db = NewContext();
        db.Reorders.Add(NewReorder(ReorderStatus.Pending));
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();

        var result = await Service(db).CreateAsync(PaintId, 5, "manager@craftstore.test");

        Assert.Equal(ReorderOutcome.AlreadyPending, result.Outcome);
        Assert.Equal(1, await db.Reorders.CountAsync());
    }

    [Fact]
    public async Task Receive_AddsTheQuantityWithASingleIncrement()
    {
        var reorderId = await PendingReorderIdAsync(10);

        await using var db = NewContext();
        var result = await Service(db).ReceiveAsync(reorderId, "manager@craftstore.test");

        Assert.Equal(ReorderOutcome.Done, result.Outcome);
        Assert.Equal(StartingStock + 10, await StockAsync());
        await using var fresh = NewContext();
        var reorder = await fresh.Reorders.SingleAsync(r => r.Id == reorderId);
        Assert.Equal(ReorderStatus.Received, reorder.Status);
        Assert.Equal("manager@craftstore.test", reorder.ResolvedByEmail);
        Assert.NotNull(reorder.ResolvedAtUtc);
    }

    [Fact]
    public async Task Receive_IsNotLostWhenASaleHappensAtTheSameTime()
    {
        var reorderId = await PendingReorderIdAsync(10);

        // A sale (Checkout) has already read the stock (24) and is about to save 23...
        await using var sale = NewContext();
        var product = await sale.Products.SingleAsync(p => p.Id == PaintId);
        product.StockQuantity -= 1;

        // ...when the Reorder is marked received.
        await using (var db = NewContext())
            Assert.Equal(ReorderOutcome.Done, (await Service(db).ReceiveAsync(reorderId, "manager@craftstore.test")).Outcome);
        Assert.Equal(StartingStock + 10, await StockAsync());

        // The sale's stale "23" must not overwrite the received units: StockQuantity is a concurrency token, so its
        // save fails (Checkout then sends the shopper to review the Cart, and a retry reads the new stock).
        await Assert.ThrowsAsync<DbUpdateConcurrencyException>(() => sale.SaveChangesAsync());
        Assert.Equal(StartingStock + 10, await StockAsync());

        // A sale that reads after the receive sells from the new total.
        await using var retry = NewContext();
        (await retry.Products.SingleAsync(p => p.Id == PaintId)).StockQuantity -= 1;
        await retry.SaveChangesAsync();
        Assert.Equal(StartingStock + 10 - 1, await StockAsync());
    }

    /// <summary>
    /// A second Mark received (a double click, or a second Manager) adds nothing. Run one after the other here; when
    /// two truly overlap, the claim UPDATE's "WHERE Status = Pending" lets only one of them flip the Reorder, and the
    /// other's transaction adds no stock.
    /// </summary>
    [Fact]
    public async Task Receive_ASecondReceiveAddsNothing()
    {
        var reorderId = await PendingReorderIdAsync(7);

        await using var first = NewContext();
        await using var second = NewContext();
        var results = new[]
        {
            await Service(first).ReceiveAsync(reorderId, "manager@craftstore.test"),
            await Service(second).ReceiveAsync(reorderId, "other-manager@craftstore.test")
        };

        Assert.Equal([ReorderOutcome.Done, ReorderOutcome.NotPending], results.Select(r => r.Outcome));
        Assert.Equal(StartingStock + 7, await StockAsync());
    }

    [Fact]
    public async Task Cancel_LeavesStockUnchangedAndCannotBeReceivedAfterwards()
    {
        var reorderId = await PendingReorderIdAsync(12);

        await using var db = NewContext();
        Assert.Equal(ReorderOutcome.Done, (await Service(db).CancelAsync(reorderId, "manager@craftstore.test")).Outcome);
        Assert.Equal(ReorderOutcome.NotPending, (await Service(db).ReceiveAsync(reorderId, "manager@craftstore.test")).Outcome);

        Assert.Equal(StartingStock, await StockAsync());
    }
}

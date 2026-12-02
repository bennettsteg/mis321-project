using CraftStore.Web.Data;
using CraftStore.Web.Models;
using Microsoft.EntityFrameworkCore;

namespace CraftStore.Web.Services.Carts;

public class CartService(CraftStoreDbContext db, TimeProvider clock) : ICartService
{
    /// <summary>A Guest Cart with no activity for this long is expired. The cookie lifetime matches.</summary>
    public static readonly TimeSpan GuestCartLifetime = TimeSpan.FromDays(30);

    private const int StalePurgeBatchSize = 50;

    public async Task<CartView> GetCartAsync(CartOwner owner)
    {
        var cartId = await FindCartIdAsync(owner);
        if (cartId is null)
            return CartView.Empty;

        var lines = await db.CartItems
            .Where(i => i.CartId == cartId)
            .OrderBy(i => i.Id)
            .Select(i => new CartLineView(
                i.ProductId,
                i.Product!.Name,
                i.Product.Aisle,
                i.Product.Price,
                // Never show more than the store has, whatever was stored when stock was higher.
                Math.Min(i.Quantity, Math.Max(i.Product.StockQuantity, 0)),
                i.Product.StockQuantity,
                i.Quantity))
            .ToListAsync();

        return new CartView(lines);
    }

    public async Task<CartChange> AddAsync(CartOwner owner, int productId, int quantity = 1)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(quantity, 1);

        var stock = await StockOfAsync(productId);
        if (stock is null)
            return CartChange.ProductNotFound;
        if (stock <= 0)
            return CartChange.OutOfStock;

        var cart = await GetOrCreateCartAsync(owner);
        await PurgeStaleGuestCartsAsync(except: cart);

        var item = cart.Items.SingleOrDefault(i => i.ProductId == productId);
        var wanted = (long)(item?.Quantity ?? 0) + quantity;
        var capped = Math.Min(wanted, stock.Value);

        if (item is null)
            cart.Items.Add(new CartItem { ProductId = productId, Quantity = (int)capped });
        else
            item.Quantity = (int)capped;

        cart.LastActivityUtc = Now;
        await db.SaveChangesAsync();
        return capped < wanted ? CartChange.CappedAtStock : CartChange.Applied;
    }

    public async Task<CartChange> SetQuantityAsync(CartOwner owner, int productId, int quantity)
    {
        var cart = await FindCartAsync(owner);
        var item = cart?.Items.SingleOrDefault(i => i.ProductId == productId);
        if (cart is null || item is null)
            return CartChange.Applied; // Only existing lines change; adding is AddAsync's job.

        var stock = await StockOfAsync(productId);
        if (quantity <= 0)
        {
            await RemoveLineAsync(cart, item);
            return CartChange.Removed;
        }

        if (stock is null or <= 0)
        {
            await RemoveLineAsync(cart, item);
            return stock is null ? CartChange.ProductNotFound : CartChange.OutOfStock;
        }

        item.Quantity = Math.Min(quantity, stock.Value);
        cart.LastActivityUtc = Now;
        await db.SaveChangesAsync();
        return item.Quantity < quantity ? CartChange.CappedAtStock : CartChange.Applied;
    }

    public async Task RemoveAsync(CartOwner owner, int productId)
    {
        var cart = await FindCartAsync(owner);
        var item = cart?.Items.SingleOrDefault(i => i.ProductId == productId);
        if (cart is null || item is null)
            return;

        await RemoveLineAsync(cart, item);
    }

    public async Task ClearAsync(CartOwner owner)
    {
        var cart = await FindCartAsync(owner);
        if (cart is null)
            return;

        // Removing the Cart row also removes its lines (cascade delete); the next add starts a fresh Cart.
        db.Carts.Remove(cart);
        await db.SaveChangesAsync();
    }

    public Task<bool> GuestCartExistsAsync(string guestToken) =>
        db.Carts.AnyAsync(c => c.GuestToken == guestToken && c.CustomerId == null);

    public async Task MergeGuestCartAsync(string guestToken, int customerId)
    {
        var guestCart = await db.Carts
            .Include(c => c.Items)
            .SingleOrDefaultAsync(c => c.GuestToken == guestToken && c.CustomerId == null);
        if (guestCart is null)
            return;

        // An expired Guest Cart is not merged, only discarded.
        if (!IsStale(guestCart) && guestCart.Items.Count > 0)
        {
            var customerCart = await GetOrCreateCartAsync(CartOwner.Customer(customerId));
            var productIds = guestCart.Items.Select(i => i.ProductId).ToList();
            var stockByProduct = await db.Products
                .Where(p => productIds.Contains(p.Id))
                .ToDictionaryAsync(p => p.Id, p => p.StockQuantity);

            foreach (var guestItem in guestCart.Items)
            {
                if (!stockByProduct.TryGetValue(guestItem.ProductId, out var stock) || stock <= 0)
                    continue;

                var existing = customerCart.Items.SingleOrDefault(i => i.ProductId == guestItem.ProductId);
                if (existing is null)
                {
                    customerCart.Items.Add(new CartItem
                    {
                        ProductId = guestItem.ProductId,
                        Quantity = Math.Min(guestItem.Quantity, stock)
                    });
                }
                else
                {
                    // Quantities add, capped at stock; a line already above stock is never raised further.
                    var sum = (long)existing.Quantity + guestItem.Quantity;
                    existing.Quantity = (int)Math.Max(existing.Quantity, Math.Min(sum, stock));
                }
            }

            customerCart.LastActivityUtc = Now;
        }

        db.Carts.Remove(guestCart);
        await db.SaveChangesAsync();
    }

    private DateTime Now => clock.GetUtcNow().UtcDateTime;

    /// <summary>A Guest Cart last active before this moment is expired.</summary>
    private DateTime StaleCutoff => Now - GuestCartLifetime;

    private bool IsStale(Cart cart) =>
        cart.CustomerId is null && cart.LastActivityUtc < StaleCutoff;

    private Task<int?> StockOfAsync(int productId) =>
        db.Products.Where(p => p.Id == productId).Select(p => (int?)p.StockQuantity).SingleOrDefaultAsync();

    private async Task RemoveLineAsync(Cart cart, CartItem item)
    {
        cart.Items.Remove(item);
        db.CartItems.Remove(item);
        cart.LastActivityUtc = Now;
        await db.SaveChangesAsync();
    }

    /// <summary>
    /// Read path: id of the owner's live Cart. An expired Guest Cart reads as none (purged on a later write).
    /// </summary>
    private async Task<int?> FindCartIdAsync(CartOwner owner)
    {
        if (owner.CustomerId is int customerId)
            return await db.Carts.Where(c => c.CustomerId == customerId).Select(c => (int?)c.Id).SingleOrDefaultAsync();

        if (string.IsNullOrEmpty(owner.GuestToken))
            return null;

        var cutoff = StaleCutoff;
        return await db.Carts
            .Where(c => c.GuestToken == owner.GuestToken && c.CustomerId == null && c.LastActivityUtc >= cutoff)
            .Select(c => (int?)c.Id)
            .SingleOrDefaultAsync();
    }

    /// <summary>
    /// Write path: the owner's Cart with items, or null. An expired Guest Cart is emptied and reused.
    /// </summary>
    private async Task<Cart?> FindCartAsync(CartOwner owner)
    {
        var query = db.Carts.Include(c => c.Items);
        var cart = owner switch
        {
            { CustomerId: int customerId } => await query.SingleOrDefaultAsync(c => c.CustomerId == customerId),
            { GuestToken: { Length: > 0 } token } => await query.SingleOrDefaultAsync(c => c.GuestToken == token && c.CustomerId == null),
            _ => null
        };

        if (cart is not null && IsStale(cart))
        {
            db.CartItems.RemoveRange(cart.Items);
            cart.Items.Clear();
        }

        return cart;
    }

    private async Task<Cart> GetOrCreateCartAsync(CartOwner owner)
    {
        var cart = await FindCartAsync(owner);
        if (cart is not null)
            return cart;

        if (owner.CustomerId is null && string.IsNullOrEmpty(owner.GuestToken))
            throw new ArgumentException("A Guest needs a cart token to own a Cart.", nameof(owner));

        cart = new Cart
        {
            CustomerId = owner.CustomerId,
            GuestToken = owner.CustomerId is null ? owner.GuestToken : null,
            LastActivityUtc = Now
        };
        db.Carts.Add(cart);
        return cart;
    }

    /// <summary>
    /// Lazy cleanup: each write drops a batch of expired Guest Carts, so no scheduled job is needed.
    /// </summary>
    private async Task PurgeStaleGuestCartsAsync(Cart except)
    {
        var cutoff = StaleCutoff;
        var stale = await db.Carts
            .Where(c => c.CustomerId == null && c.LastActivityUtc < cutoff && c.GuestToken != except.GuestToken)
            .OrderBy(c => c.LastActivityUtc)
            .Include(c => c.Items)
            .Take(StalePurgeBatchSize)
            .ToListAsync();
        db.Carts.RemoveRange(stale);
    }
}

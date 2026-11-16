using CraftStore.Web.Data;
using CraftStore.Web.Models;
using CraftStore.Web.Services.Carts;
using Microsoft.EntityFrameworkCore;

namespace CraftStore.Web.Services.Orders;

/// <summary>
/// Stock is guarded by <c>Product.StockQuantity</c> being a concurrency token: the save only succeeds if every
/// Product still has the stock this checkout read, so two checkouts can never both take the last unit. On a conflict
/// the whole attempt is re-read and re-validated.
/// </summary>
public class CheckoutService(CraftStoreDbContext db, TimeProvider clock) : ICheckoutService
{
    private const int MaxAttempts = 5;

    public async Task<CheckoutResult> CheckoutAsync(CartOwner owner, CheckoutContact? guestContact)
    {
        for (var attempt = 1; ; attempt++)
        {
            db.ChangeTracker.Clear();
            try
            {
                return await TryCheckoutAsync(owner, guestContact);
            }
            catch (DbUpdateConcurrencyException) when (attempt < MaxAttempts)
            {
                // Stock moved under us; read it again and decide afresh.
            }
        }
    }

    private async Task<CheckoutResult> TryCheckoutAsync(CartOwner owner, CheckoutContact? guestContact)
    {
        var cart = await FindCartAsync(owner);
        // An idle Guest Cart past its lifetime reads as no Cart everywhere else, so it does here too.
        if (cart is null || cart.Items.Count == 0 || cart.CustomerId is null && cart.LastActivityUtc < clock.GetUtcNow().UtcDateTime - CartService.GuestCartLifetime)
            return CheckoutResult.Failed(CheckoutFailure.EmptyCart);

        var contact = await ResolveContactAsync(owner, guestContact);
        if (contact is null)
            return CheckoutResult.Failed(CheckoutFailure.MissingContact);

        var productIds = cart.Items.Select(i => i.ProductId).ToList();
        var products = await db.Products.Where(p => productIds.Contains(p.Id)).ToDictionaryAsync(p => p.Id);

        var shortProducts = cart.Items
            .Where(i => !products.TryGetValue(i.ProductId, out var p) || p.StockQuantity < i.Quantity)
            .Select(i => products.TryGetValue(i.ProductId, out var p) ? p.Name : "An unavailable product")
            .ToList();
        if (shortProducts.Count > 0)
            return CheckoutResult.Failed(CheckoutFailure.InsufficientStock, shortProducts);

        var order = new Order
        {
            ConfirmationCode = await UniqueCodeAsync(),
            Channel = OrderChannel.Online,
            Status = OrderStatus.Placed,
            CustomerId = owner.CustomerId,
            ContactName = contact.Name,
            ContactEmail = contact.Email,
            PlacedUtc = clock.GetUtcNow().UtcDateTime
        };

        foreach (var item in cart.Items)
        {
            var product = products[item.ProductId];
            product.StockQuantity -= item.Quantity;
            order.Lines.Add(new OrderLine { ProductId = product.Id, Quantity = item.Quantity, UnitPrice = product.Price });
        }

        order.Total = order.Lines.Sum(l => l.UnitPrice * l.Quantity);

        db.Orders.Add(order);
        db.CartItems.RemoveRange(cart.Items);
        await db.SaveChangesAsync();

        return CheckoutResult.Placed(order.ConfirmationCode);
    }

    private Task<Cart?> FindCartAsync(CartOwner owner)
    {
        var carts = db.Carts.Include(c => c.Items);
        return owner switch
        {
            { CustomerId: int customerId } => carts.SingleOrDefaultAsync(c => c.CustomerId == customerId),
            { GuestToken: { Length: > 0 } token } => carts.SingleOrDefaultAsync(c => c.GuestToken == token && c.CustomerId == null),
            _ => Task.FromResult<Cart?>(null)
        };
    }

    private async Task<CheckoutContact?> ResolveContactAsync(CartOwner owner, CheckoutContact? guestContact)
    {
        if (owner.CustomerId is int customerId)
        {
            var customer = await db.Customers.AsNoTracking().SingleOrDefaultAsync(c => c.Id == customerId);
            return customer is null ? null : new CheckoutContact(customer.Name, customer.Email);
        }

        return guestContact is { Name: { Length: > 0 }, Email: { Length: > 0 } } ? guestContact : null;
    }

    /// <summary>Collisions are astronomically unlikely, but the code is the sole key, so check rather than assume.</summary>
    private async Task<string> UniqueCodeAsync()
    {
        while (true)
        {
            var code = OrderConfirmationCode.Generate();
            if (!await db.Orders.AnyAsync(o => o.ConfirmationCode == code))
                return code;
        }
    }
}

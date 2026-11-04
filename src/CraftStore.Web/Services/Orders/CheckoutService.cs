using System.ComponentModel.DataAnnotations;
using CraftStore.Web.Data;
using CraftStore.Web.Models;
using CraftStore.Web.Services.Carts;
using Microsoft.EntityFrameworkCore;

namespace CraftStore.Web.Services.Orders;

public class CheckoutService(CraftStoreDbContext db, ICartService cartService, TimeProvider clock) : ICheckoutService
{
    private const int CodeAttempts = 5;

    public async Task<CheckoutResult> PlaceOrderAsync(CartOwner owner, CheckoutForm form, decimal? expectedTotal = null)
    {
        // 1. Read the Cart fresh: current prices, quantities limited to current stock.
        var cart = await cartService.GetCartAsync(owner);
        if (cart.Lines.Count == 0)
            return CheckoutResult.EmptyCart;

        // 2. Check what the shopper typed. Nothing below runs unless every field is acceptable.
        var errors = Validate(form);
        if (errors.Count > 0)
            return CheckoutResult.Invalid(errors);

        // 3. The shopper must buy exactly what their Cart says. If anything sold out or stock dropped below the
        //    quantity they chose, send them back to the Cart, which explains what changed.
        if (!cart.CanCheckout)
            return CheckoutResult.CartNeedsReview;

        var totals = cart.Totals;
        if (expectedTotal is not null && expectedTotal != totals.Total)
            return CheckoutResult.TotalChanged;

        // 4. Load the Products being bought (tracked, so EF saves our stock changes) and reduce their stock.
        var productIds = cart.Lines.Select(l => l.ProductId).ToList();
        var products = await db.Products.Where(p => productIds.Contains(p.Id)).ToDictionaryAsync(p => p.Id);
        if (cart.Lines.Any(l => !products.TryGetValue(l.ProductId, out var p) || p.StockQuantity < l.Quantity))
            return CheckoutResult.CartNeedsReview;
        foreach (var line in cart.Lines)
            products[line.ProductId].StockQuantity -= line.Quantity;

        var order = new Order
        {
            ConfirmationCode = await NewUniqueCodeAsync(),
            Channel = OrderChannel.Online,
            Status = OrderStatus.Placed,
            PlacedAtUtc = clock.GetUtcNow().UtcDateTime,
            CustomerId = owner.CustomerId,
            ContactEmail = form.Email.Trim(),
            ShipName = form.FullName.Trim(),
            ShipAddressLine1 = form.AddressLine1.Trim(),
            ShipAddressLine2 = string.IsNullOrWhiteSpace(form.AddressLine2) ? null : form.AddressLine2.Trim(),
            ShipCity = form.City.Trim(),
            ShipState = form.State.Trim().ToUpperInvariant(),
            ShipPostalCode = form.PostalCode.Trim(),
            PaymentCardLast4 = DemoCard.Last4(form.CardNumber),
            // The amounts are copied onto the Order, so a later rate or price change never alters it.
            Subtotal = totals.Subtotal,
            ShippingFee = totals.Shipping,
            Tax = totals.Tax,
            Total = totals.Total,
            Items = cart.Lines.Select(l => new OrderItem
            {
                ProductId = l.ProductId,
                ProductName = l.Name,
                UnitPrice = l.UnitPrice,
                Quantity = l.Quantity,
                LineTotal = l.LineTotal
            }).ToList()
        };
        db.Orders.Add(order);

        // 5. Save. CartService uses this same request's DbContext, so its ClearAsync writes the new Order, the stock
        //    changes and the Cart removal in ONE SaveChanges, which the database runs as one transaction: either all
        //    of it happens or none of it does. The extra SaveChanges is a no-op safety net if ClearAsync saved nothing.
        try
        {
            await cartService.ClearAsync(owner);
            await db.SaveChangesAsync();
        }
        catch (DbUpdateConcurrencyException)
        {
            // Another shopper changed one of these Products' stock between our read and our save (StockQuantity is a
            // concurrency token). Nothing was written; forget our pending changes and let the shopper review the Cart.
            db.ChangeTracker.Clear();
            return CheckoutResult.CartNeedsReview;
        }

        return CheckoutResult.Placed(order.ConfirmationCode);
    }

    private Dictionary<string, string> Validate(CheckoutForm form)
    {
        var results = new List<ValidationResult>();
        Validator.TryValidateObject(form, new ValidationContext(form), results, validateAllProperties: true);

        var errors = new Dictionary<string, string>();
        foreach (var result in results)
            foreach (var member in result.MemberNames)
                errors.TryAdd(member, result.ErrorMessage ?? "This field is not valid.");

        // Card checks that need code; only run when the field passed its simple rules, so one message per field.
        if (!errors.ContainsKey(nameof(CheckoutForm.CardNumber)) && !DemoCard.IsValidNumber(form.CardNumber))
            errors[nameof(CheckoutForm.CardNumber)] = "Enter a valid card number. For this demo, use 4242 4242 4242 4242.";
        if (!errors.ContainsKey(nameof(CheckoutForm.CardExpiry)) && DemoCard.IsExpired(form.CardExpiry, clock.GetUtcNow()))
            errors[nameof(CheckoutForm.CardExpiry)] = "This card has expired.";

        return errors;
    }

    /// <summary>Collisions are astronomically unlikely (31^8 codes), but the unique index would reject one, so check first.</summary>
    private async Task<string> NewUniqueCodeAsync()
    {
        for (var attempt = 0; attempt < CodeAttempts; attempt++)
        {
            var code = OrderConfirmationCode.New();
            if (!await db.Orders.AnyAsync(o => o.ConfirmationCode == code))
                return code;
        }
        throw new InvalidOperationException("Could not generate a unique Order Confirmation Code.");
    }
}

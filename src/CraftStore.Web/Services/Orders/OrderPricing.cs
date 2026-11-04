namespace CraftStore.Web.Services.Orders;

/// <summary>
/// The store's money rules, in one place. Cart, Checkout and the saved Order all use <see cref="For"/>, so the
/// numbers a shopper sees are the numbers that get saved. Change the constants here to change the rates.
/// </summary>
public static class OrderPricing
{
    /// <summary>Flat shipping fee per Order.</summary>
    public const decimal ShippingFee = 5.99m;

    /// <summary>Sales tax rate, applied to the item subtotal only (never to shipping).</summary>
    public const decimal SalesTaxRate = 0.08m;

    /// <summary>The four amounts for an item subtotal. An empty Cart (subtotal zero) is charged nothing, not shipping.</summary>
    public static OrderTotals For(decimal subtotal)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(subtotal);
        if (subtotal == 0)
            return OrderTotals.Zero;

        // Round half a cent up (0.125 -> 0.13), the way receipts usually do, not banker's rounding (0.125 -> 0.12).
        var tax = Math.Round(subtotal * SalesTaxRate, 2, MidpointRounding.AwayFromZero);
        return new OrderTotals(subtotal, ShippingFee, tax, subtotal + ShippingFee + tax);
    }
}

public record OrderTotals(decimal Subtotal, decimal Shipping, decimal Tax, decimal Total)
{
    public static readonly OrderTotals Zero = new(0m, 0m, 0m, 0m);
}

using CraftStore.Web.Services.Orders;

namespace CraftStore.Web.Services.Carts;

/// <summary>A Cart as displayed: prices and stock are the Products' current values, never stored copies.</summary>
public record CartView(IReadOnlyList<CartLineView> Lines)
{
    public static readonly CartView Empty = new([]);

    /// <summary>Units the shopper can actually buy right now (quantities already limited to stock).</summary>
    public int ItemCount => Lines.Sum(l => l.Quantity);

    public decimal Subtotal => Lines.Sum(l => l.LineTotal);

    /// <summary>Subtotal, shipping, tax and total, by the same rules Checkout saves on the Order.</summary>
    public OrderTotals Totals => OrderPricing.For(Subtotal);

    /// <summary>
    /// Checkout is open only when the Cart can be bought exactly as saved: not empty, nothing sold out, and no line
    /// whose quantity stock has since reduced. The shopper fixes those on the Cart page first (remove, or Update).
    /// </summary>
    public bool CanCheckout => Lines.Count > 0 && !Lines.Any(l => l.OutOfStock || l.LimitedByStock);
}

/// <param name="Quantity">The stored quantity limited to current stock, so it never exceeds what the store has.</param>
/// <param name="Stock">Current stock of the Product.</param>
/// <param name="StoredQuantity">What was saved in the Cart; higher than <paramref name="Quantity"/> only when stock has since dropped.</param>
public record CartLineView(int ProductId, string Name, string Aisle, decimal UnitPrice, int Quantity, int Stock, int StoredQuantity)
{
    public decimal LineTotal => UnitPrice * Quantity;
    public bool OutOfStock => Stock <= 0;
    public bool LimitedByStock => StoredQuantity > Quantity;
}

namespace CraftStore.Web.Services.Carts;

/// <summary>A Cart as displayed: prices and stock are the Products' current values, never stored copies.</summary>
public record CartView(IReadOnlyList<CartLineView> Lines)
{
    public static readonly CartView Empty = new([]);

    /// <summary>Units the shopper can actually buy right now (quantities already limited to stock).</summary>
    public int ItemCount => Lines.Sum(l => l.Quantity);

    public decimal Subtotal => Lines.Sum(l => l.LineTotal);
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

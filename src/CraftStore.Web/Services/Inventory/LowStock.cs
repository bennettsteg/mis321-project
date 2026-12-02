namespace CraftStore.Web.Services.Inventory;

/// <summary>Where a Product's stock stands against the store-wide Low Stock threshold.</summary>
public enum StockLevel
{
    InStock,
    Low,
    Out
}

/// <summary>
/// The store-wide Low Stock rule (GLOSSARY.md): one threshold for every Product, no per-Product reorder levels. Used
/// by the Products page highlight and Reporting's Low Stock list and KPI tile.
/// </summary>
public static class LowStock
{
    /// <summary>A Product with this many units or fewer (but more than zero) is Low Stock.</summary>
    public const int Threshold = 5;

    public static StockLevel LevelOf(int stockQuantity) => stockQuantity switch
    {
        <= 0 => StockLevel.Out,
        <= Threshold => StockLevel.Low,
        _ => StockLevel.InStock
    };
}

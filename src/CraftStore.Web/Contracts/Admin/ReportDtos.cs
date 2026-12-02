namespace CraftStore.Web.Contracts.Admin;

// Reporting (Manager only). Every money figure is merchandise sales - Order subtotals, before tax and shipping - and
// Returned Orders are left out of every figure, since their money went back. Days are the store's local days.

/// <summary>The headline tiles: today so far (in the store's time zone), and how many Products are Low Stock or out right now.</summary>
public record KpiReport(
    decimal RevenueToday,
    int OrdersToday,
    int LowStockCount,
    int OutOfStockCount,
    DateOnly Today,
    DateTime GeneratedAtUtc);

/// <summary>
/// Which sales count: store days <see cref="From"/> to <see cref="To"/> inclusive, optionally one Channel ("Online" or
/// "InStore") and optionally one Category. With a Category, an Order's revenue is only its lines in that Category, and
/// only Orders with such a line count.
/// </summary>
public record SalesFilter(DateOnly From, DateOnly To, string? Channel = null, int? CategoryId = null)
{
    public int Days => To.DayNumber - From.DayNumber + 1;
}

/// <summary>What the Reporting filters can offer: the Categories, the Channels and the dates a custom range may use.</summary>
public record ReportFilterOptions(
    DateOnly Today,
    DateOnly? EarliestOrderDate,
    int MaxRangeDays,
    IReadOnlyList<int> PresetDays,
    IReadOnlyList<string> Channels,
    IReadOnlyList<CategoryOption> Categories);

public record CategoryOption(int Id, string Name);

/// <summary>The sales charts for the <see cref="Days"/> store days <see cref="From"/> to <see cref="To"/>, narrowed by the filter.</summary>
public record SalesReport(
    int Days,
    DateOnly From,
    DateOnly To,
    string? Channel,
    int? CategoryId,
    SalesTotals Totals,
    IReadOnlyList<DailySales> Daily,
    IReadOnlyList<ChannelSales> Channels,
    IReadOnlyList<ProductSales> TopProducts,
    IReadOnlyList<CategorySales> Categories,
    DateTime GeneratedAtUtc);

public record SalesTotals(decimal Revenue, int Orders, decimal AverageOrderValue);

/// <summary>One store day. Every day in the range is present, with zeros on a day with no sales.</summary>
public record DailySales(DateOnly Date, decimal Revenue, int Orders, decimal AverageOrderValue);

/// <summary>Online or InStore. Both are always present.</summary>
public record ChannelSales(string Channel, decimal Revenue, int Orders);

public record ProductSales(int ProductId, string Name, decimal Revenue, int Units);

/// <summary>Revenue by the Product's current Category. Every Category is present.</summary>
public record CategorySales(int CategoryId, string Name, decimal Revenue);

/// <summary>
/// The inventory section. Stock value is retail value - units on hand times the current Price - since the store
/// records no cost price. Low Stock uses the single store-wide threshold (LowStock.Threshold). With
/// <see cref="CategoryId"/> set, every figure covers only that Category's Products.
/// </summary>
public record InventoryReport(
    int? CategoryId,
    decimal TotalStockValue,
    int TotalUnits,
    int LowStockThreshold,
    int LowStockCount,
    int OutOfStockCount,
    int SlowMoverDays,
    IReadOnlyList<CategoryStock> Categories,
    IReadOnlyList<LowStockItem> LowStock,
    IReadOnlyList<SlowMover> SlowMovers,
    DateTime GeneratedAtUtc);

/// <summary>Stock on hand in one Category. Every Category is present.</summary>
public record CategoryStock(int CategoryId, string Name, int Units, decimal Value, int Products);

/// <summary>A Low Stock or out-of-stock Product (StockLevel "Low" or "Out"), with its Pending Reorder if any.</summary>
public record LowStockItem(int ProductId, string Name, string CategoryName, string Aisle, int StockQuantity, string StockLevel, int? PendingReorderQuantity);

/// <summary>One Product's stock, for the inventory export's full list.</summary>
public record ProductStock(int ProductId, string Name, string CategoryName, string Aisle, decimal Price, int StockQuantity, decimal StockValue, string StockLevel);

/// <summary>An in-stock Product with no sale in the last <see cref="InventoryReport.SlowMoverDays"/> days. LastSoldOn is null if it never sold.</summary>
public record SlowMover(int ProductId, string Name, string CategoryName, int StockQuantity, decimal StockValue, DateOnly? LastSoldOn);

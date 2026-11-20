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

/// <summary>The sales charts for the last <see cref="Days"/> store days, today included.</summary>
public record SalesReport(
    int Days,
    DateOnly From,
    DateOnly To,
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
/// records no cost price. Low Stock uses the single store-wide threshold (LowStock.Threshold).
/// </summary>
public record InventoryReport(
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

/// <summary>An in-stock Product with no sale in the last <see cref="InventoryReport.SlowMoverDays"/> days. LastSoldOn is null if it never sold.</summary>
public record SlowMover(int ProductId, string Name, string CategoryName, int StockQuantity, decimal StockValue, DateOnly? LastSoldOn);

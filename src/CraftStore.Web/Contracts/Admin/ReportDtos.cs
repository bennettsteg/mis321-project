namespace CraftStore.Web.Contracts.Admin;

// Reporting (Manager only). Every money figure is merchandise sales - Order subtotals, before tax and shipping - and
// Returned Orders are left out of every figure, since their money went back. Days are the store's local days.

/// <summary>The headline tiles: today so far, in the store's time zone.</summary>
public record KpiReport(decimal RevenueToday, int OrdersToday, DateOnly Today, DateTime GeneratedAtUtc);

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

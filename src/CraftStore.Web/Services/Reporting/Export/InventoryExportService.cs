using CraftStore.Web.Contracts.Admin;

namespace CraftStore.Web.Services.Reporting.Export;

/// <summary>
/// The Inventory report as a file (Manager only): the same figures as the Reporting page's inventory section, from
/// the same <see cref="IReportingService"/> calls, plus a full list of every Product's stock. An optional Category
/// narrows every table, as it does on the page.
/// </summary>
public interface IInventoryExportService
{
    /// <summary>The file, or null when <paramref name="categoryId"/> names no Category.</summary>
    Task<ReportFile?> ExportAsync(ReportFormat format, int? categoryId);
}

public record ReportFile(byte[] Content, string ContentType, string FileName);

public class InventoryExportService(IReportingService reports, StoreCalendar calendar, IEnumerable<IReportWriter> writers)
    : IInventoryExportService
{
    public async Task<ReportFile?> ExportAsync(ReportFormat format, int? categoryId)
    {
        var options = await reports.GetFilterOptionsAsync();
        var category = categoryId is null ? null : options.Categories.FirstOrDefault(c => c.Id == categoryId);
        if (categoryId is not null && category is null) return null;

        var inventory = await reports.GetInventoryAsync(categoryId);
        var products = await reports.GetProductStockAsync(categoryId);
        var document = Build(inventory, products, category, calendar.Today);

        var writer = writers.Single(w => w.Format == format);
        var scope = category is null ? "all" : Slug(category.Name);
        return new ReportFile(writer.Write(document), writer.ContentType,
            $"inventory-report-{scope}-{calendar.Today:yyyy-MM-dd}.{writer.Extension}");
    }

    public static ReportDocument Build(InventoryReport inv, IReadOnlyList<ProductStock> products, CategoryOption? category, DateOnly today)
    {
        var scope = category is null ? "All Categories" : $"Category: {category.Name}";
        var subtitle = $"{scope} · stock as of {today:MMMM d, yyyy} · stock value is retail value (units on hand × current price)";

        var summary = new ReportTable("Summary", ["Measure", "Value"],
        [
            ["Total stock value", inv.TotalStockValue],
            ["Units on hand", inv.TotalUnits],
            ["Products", products.Count],
            [$"Low Stock ({inv.LowStockThreshold} or fewer units)", inv.LowStockCount],
            ["Out of stock", inv.OutOfStockCount],
            [$"Slow movers (no sale in {inv.SlowMoverDays} days)", inv.SlowMovers.Count],
            ["Stock value in slow movers", inv.SlowMovers.Sum(s => s.StockValue)]
        ]);

        var byCategory = new ReportTable("Stock by Category", ["Category", "Products", "Units", "Stock value"],
            inv.Categories.Select(c => Row(c.Name, c.Products, c.Units, c.Value)).ToList());

        var lowStock = new ReportTable("Low Stock and out of stock", ["Product", "Category", "Aisle", "Units", "Level", "Reorder pending"],
            inv.LowStock.Select(i => Row(i.Name, i.CategoryName, i.Aisle, i.StockQuantity, LevelLabel(i.StockLevel), i.PendingReorderQuantity)).ToList());

        var slowMovers = new ReportTable("Slow movers", ["Product", "Category", "Units", "Stock value", "Last sold"],
            inv.SlowMovers.Select(s => Row(s.Name, s.CategoryName, s.StockQuantity, s.StockValue, (object?)s.LastSoldOn ?? "Never")).ToList());

        var all = new ReportTable("All Products", ["Product", "Category", "Aisle", "Price", "Units", "Stock value", "Level"],
            products.Select(p => Row(p.Name, p.CategoryName, p.Aisle, p.Price, p.StockQuantity, p.StockValue, LevelLabel(p.StockLevel))).ToList());

        return new ReportDocument("Inventory Report", subtitle, inv.GeneratedAtUtc, [summary, byCategory, lowStock, slowMovers, all]);
    }

    private static IReadOnlyList<object?> Row(params object?[] cells) => cells;

    private static string LevelLabel(string level) => level switch
    {
        "Out" => "Out of stock",
        "Low" => "Low Stock",
        _ => "In stock"
    };

    private static string Slug(string name)
    {
        var slug = new string(name.ToLowerInvariant().Select(ch => char.IsAsciiLetterOrDigit(ch) ? ch : '-').ToArray());
        while (slug.Contains("--")) slug = slug.Replace("--", "-");
        return slug.Trim('-') is { Length: > 0 } s ? s : "category";
    }
}

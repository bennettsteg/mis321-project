using CraftStore.Web.Contracts.Admin;
using CraftStore.Web.Data;
using CraftStore.Web.Models;
using CraftStore.Web.Services.Inventory;
using Microsoft.EntityFrameworkCore;

namespace CraftStore.Web.Services.Reporting;

/// <summary>
/// Reporting's numbers, computed live from Orders and Products on every request - there are no summary tables, so a
/// new Order shows on the next refresh. "Revenue" is merchandise sales (Order subtotals, before tax and shipping), and
/// Returned Orders are left out of every figure (see Contracts/Admin/ReportDtos.cs).
/// </summary>
public interface IReportingService
{
    Task<KpiReport> GetKpisAsync();
    Task<SalesReport> GetSalesAsync(SalesFilter filter);
    Task<InventoryReport> GetInventoryAsync(int? categoryId = null);
    Task<IReadOnlyList<ProductStock>> GetProductStockAsync(int? categoryId = null);
    Task<ReportFilterOptions> GetFilterOptionsAsync();
}

public class ReportingService(CraftStoreDbContext db, StoreCalendar calendar) : IReportingService
{
    public const int TopProductCount = 10;

    /// <summary>A slow mover is in stock with no sale in this many store days (today included).</summary>
    public const int SlowMoverDays = 30;

    /// <summary>The preset day ranges the sales charts offer.</summary>
    public static readonly int[] AllowedDays = [7, 30, 90];

    /// <summary>The longest custom date range, in store days: a year, leap day included.</summary>
    public const int MaxRangeDays = 366;

    /// <summary>Orders that count as sales: everything but Returned.</summary>
    private IQueryable<Order> Sales => db.Orders.Where(o => o.Status != OrderStatus.Returned);

    public async Task<KpiReport> GetKpisAsync()
    {
        var today = calendar.Today;
        var startUtc = calendar.StartOfDayUtc(today);

        var todays = await Sales
            .Where(o => o.PlacedAtUtc >= startUtc)
            .Select(o => o.Subtotal)
            .ToListAsync();

        var lowStock = await db.Products.CountAsync(p => p.StockQuantity > 0 && p.StockQuantity <= LowStock.Threshold);
        var outOfStock = await db.Products.CountAsync(p => p.StockQuantity <= 0);

        return new KpiReport(todays.Sum(), todays.Count, lowStock, outOfStock, today, calendar.UtcNow);
    }

    public async Task<InventoryReport> GetInventoryAsync(int? categoryId = null)
    {
        // About a hundred Products: one narrow read, then every figure below comes from the same snapshot, so the
        // tiles, chart and lists always agree with each other.
        var products = await db.Products
            .Where(p => categoryId == null || p.CategoryId == categoryId)
            .Select(p => new { p.Id, p.Name, p.Price, p.StockQuantity, p.Aisle, p.CategoryId, CategoryName = p.Category!.Name })
            .ToListAsync();
        var categories = await db.Categories.Where(c => categoryId == null || c.Id == categoryId).ToListAsync();
        var pending = await db.Reorders
            .Where(r => r.Status == ReorderStatus.Pending)
            .ToDictionaryAsync(r => r.ProductId, r => r.Quantity);

        var slowSinceUtc = calendar.StartOfDayUtc(calendar.Today.AddDays(-(SlowMoverDays - 1)));
        var lastSold = await db.OrderItems
            .Where(i => i.Order!.Status != OrderStatus.Returned)
            .GroupBy(i => i.ProductId)
            .Select(g => new { ProductId = g.Key, LastSoldUtc = g.Max(i => i.Order!.PlacedAtUtc) })
            .ToDictionaryAsync(x => x.ProductId, x => x.LastSoldUtc);

        var byCategory = categories
            .Select(c =>
            {
                var inCategory = products.Where(p => p.CategoryId == c.Id).ToList();
                return new CategoryStock(c.Id, c.Name, inCategory.Sum(p => Math.Max(p.StockQuantity, 0)),
                    inCategory.Sum(p => Math.Max(p.StockQuantity, 0) * p.Price), inCategory.Count);
            })
            .OrderByDescending(c => c.Units)
            .ThenBy(c => c.Name)
            .ToList();

        // Out of stock first, then the fewest units; ties by name.
        var lowStock = products
            .Select(p => (Product: p, Level: LowStock.LevelOf(p.StockQuantity)))
            .Where(x => x.Level != StockLevel.InStock)
            .OrderBy(x => x.Product.StockQuantity)
            .ThenBy(x => x.Product.Name)
            .Select(x => new LowStockItem(x.Product.Id, x.Product.Name, x.Product.CategoryName, x.Product.Aisle,
                x.Product.StockQuantity, x.Level.ToString(), pending.TryGetValue(x.Product.Id, out var q) ? q : null))
            .ToList();

        // Most capital tied up first: that's where dead stock costs the most.
        var slowMovers = products
            .Where(p => p.StockQuantity > 0 && !(lastSold.TryGetValue(p.Id, out var sold) && sold >= slowSinceUtc))
            .Select(p => new SlowMover(p.Id, p.Name, p.CategoryName, p.StockQuantity, p.StockQuantity * p.Price,
                lastSold.TryGetValue(p.Id, out var sold) ? calendar.ToStoreDate(sold) : null))
            .OrderByDescending(s => s.StockValue)
            .ThenBy(s => s.Name)
            .ToList();

        return new InventoryReport(
            categoryId,
            byCategory.Sum(c => c.Value),
            byCategory.Sum(c => c.Units),
            LowStock.Threshold,
            lowStock.Count(i => i.StockLevel == nameof(StockLevel.Low)),
            lowStock.Count(i => i.StockLevel == nameof(StockLevel.Out)),
            SlowMoverDays,
            byCategory,
            lowStock,
            slowMovers,
            calendar.UtcNow);
    }

    public async Task<IReadOnlyList<ProductStock>> GetProductStockAsync(int? categoryId = null)
    {
        var products = await db.Products
            .Where(p => categoryId == null || p.CategoryId == categoryId)
            .Select(p => new { p.Id, p.Name, CategoryName = p.Category!.Name, p.Aisle, p.Price, p.StockQuantity })
            .ToListAsync();
        return products
            .OrderBy(p => p.CategoryName).ThenBy(p => p.Name)
            .Select(p => new ProductStock(p.Id, p.Name, p.CategoryName, p.Aisle, p.Price, p.StockQuantity,
                Math.Max(p.StockQuantity, 0) * p.Price, LowStock.LevelOf(p.StockQuantity).ToString()))
            .ToList();
    }

    public async Task<ReportFilterOptions> GetFilterOptionsAsync()
    {
        var categories = await db.Categories.OrderBy(c => c.Name).Select(c => new CategoryOption(c.Id, c.Name)).ToListAsync();
        var earliestUtc = await db.Orders.MinAsync(o => (DateTime?)o.PlacedAtUtc);
        return new ReportFilterOptions(
            calendar.Today,
            earliestUtc is { } utc ? calendar.ToStoreDate(utc) : null,
            MaxRangeDays,
            AllowedDays,
            Enum.GetNames<OrderChannel>(),
            categories);
    }

    public async Task<SalesReport> GetSalesAsync(SalesFilter filter)
    {
        var (from, to) = (filter.From, filter.To);
        if (to < from || filter.Days > MaxRangeDays)
            throw new ArgumentOutOfRangeException(nameof(filter), filter, $"Use a range of 1 to {MaxRangeDays} days.");
        OrderChannel? channel = filter.Channel is null ? null : Enum.Parse<OrderChannel>(filter.Channel);
        var categoryId = filter.CategoryId;

        var fromUtc = calendar.StartOfDayUtc(from);
        var untilUtc = calendar.StartOfDayUtc(to.AddDays(1));   // exclusive: the start of the day after the range

        // The sales lines that count: in the range, not Returned, and in the Channel and Category if one is chosen.
        var lines = db.OrderItems.Where(i =>
            i.Order!.Status != OrderStatus.Returned
            && i.Order.PlacedAtUtc >= fromUtc && i.Order.PlacedAtUtc < untilUtc
            && (channel == null || i.Order.Channel == channel)
            && (categoryId == null || i.Product!.CategoryId == categoryId));

        // Daily and Channel figures need the store-local date of each Order, which is a time-zone conversion the
        // database can't do portably; a year is a few thousand narrow rows, so group them here. Without a Category an
        // Order's revenue is its Subtotal; with one, only its lines in that Category.
        var orders = categoryId is null
            ? await Sales
                .Where(o => o.PlacedAtUtc >= fromUtc && o.PlacedAtUtc < untilUtc && (channel == null || o.Channel == channel))
                .Select(o => new SaleRow(o.PlacedAtUtc, o.Subtotal, o.Channel))
                .ToListAsync()
            : await lines
                .GroupBy(i => new { i.OrderId, i.Order!.PlacedAtUtc, i.Order.Channel })
                .Select(g => new SaleRow(g.Key.PlacedAtUtc, g.Sum(i => i.LineTotal), g.Key.Channel))
                .ToListAsync();

        var byDay = orders
            .GroupBy(o => calendar.ToStoreDate(o.PlacedAtUtc))
            .ToDictionary(g => g.Key, g => (Revenue: g.Sum(o => o.Amount), Orders: g.Count()));
        var daily = Enumerable.Range(0, filter.Days)
            .Select(offset => from.AddDays(offset))
            .Select(date => byDay.TryGetValue(date, out var d)
                ? new DailySales(date, d.Revenue, d.Orders, Average(d.Revenue, d.Orders))
                : new DailySales(date, 0m, 0, 0m))
            .ToList();

        var channels = Enum.GetValues<OrderChannel>()
            .Select(c =>
            {
                var inChannel = orders.Where(o => o.Channel == c).ToList();
                return new ChannelSales(c.ToString(), inChannel.Sum(o => o.Amount), inChannel.Count);
            })
            .ToList();

        var topProducts = await lines
            .GroupBy(i => i.ProductId)
            .Select(g => new { ProductId = g.Key, Revenue = g.Sum(i => i.LineTotal), Units = g.Sum(i => i.Quantity) })
            .OrderByDescending(p => p.Revenue)
            .ThenBy(p => p.ProductId)
            .Take(TopProductCount)
            .ToListAsync();
        var topIds = topProducts.Select(p => p.ProductId).ToList();
        var names = await db.Products.Where(p => topIds.Contains(p.Id)).ToDictionaryAsync(p => p.Id, p => p.Name);

        var revenueByCategory = await lines
            .GroupBy(i => i.Product!.CategoryId)
            .Select(g => new { CategoryId = g.Key, Revenue = g.Sum(i => i.LineTotal) })
            .ToDictionaryAsync(c => c.CategoryId, c => c.Revenue);
        var categories = (await db.Categories.Where(c => categoryId == null || c.Id == categoryId).OrderBy(c => c.Name).ToListAsync())
            .Select(c => new CategorySales(c.Id, c.Name, revenueByCategory.GetValueOrDefault(c.Id)))
            .OrderByDescending(c => c.Revenue)
            .ThenBy(c => c.Name)
            .ToList();

        var revenue = orders.Sum(o => o.Amount);
        return new SalesReport(
            filter.Days, from, to, channel?.ToString(), categoryId,
            new SalesTotals(revenue, orders.Count, Average(revenue, orders.Count)),
            daily,
            channels,
            topProducts.Select(p => new ProductSales(p.ProductId, names.GetValueOrDefault(p.ProductId, $"Product {p.ProductId}"), p.Revenue, p.Units)).ToList(),
            categories,
            calendar.UtcNow);
    }

    private sealed record SaleRow(DateTime PlacedAtUtc, decimal Amount, OrderChannel Channel);

    private static decimal Average(decimal revenue, int orders) =>
        orders == 0 ? 0m : Math.Round(revenue / orders, 2, MidpointRounding.AwayFromZero);
}

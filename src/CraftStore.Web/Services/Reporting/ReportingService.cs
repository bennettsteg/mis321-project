using CraftStore.Web.Contracts.Admin;
using CraftStore.Web.Data;
using CraftStore.Web.Models;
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
    Task<SalesReport> GetSalesAsync(int days);
}

public class ReportingService(CraftStoreDbContext db, StoreCalendar calendar) : IReportingService
{
    public const int TopProductCount = 10;

    /// <summary>The day ranges the sales charts offer.</summary>
    public static readonly int[] AllowedDays = [7, 30, 90];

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

        return new KpiReport(todays.Sum(), todays.Count, today, calendar.UtcNow);
    }

    public async Task<SalesReport> GetSalesAsync(int days)
    {
        if (!AllowedDays.Contains(days))
            throw new ArgumentOutOfRangeException(nameof(days), days, "Use 7, 30 or 90 days.");

        var to = calendar.Today;
        var from = to.AddDays(-(days - 1));
        var fromUtc = calendar.StartOfDayUtc(from);

        // Daily and Channel figures need the store-local date of each Order, which is a time-zone conversion the
        // database can't do portably; a 90-day window is a few hundred narrow rows, so group them here.
        var orders = await Sales
            .Where(o => o.PlacedAtUtc >= fromUtc)
            .Select(o => new { o.PlacedAtUtc, o.Subtotal, o.Channel })
            .ToListAsync();

        var byDay = orders
            .GroupBy(o => calendar.ToStoreDate(o.PlacedAtUtc))
            .ToDictionary(g => g.Key, g => (Revenue: g.Sum(o => o.Subtotal), Orders: g.Count()));
        var daily = Enumerable.Range(0, days)
            .Select(offset => from.AddDays(offset))
            .Select(date => byDay.TryGetValue(date, out var d)
                ? new DailySales(date, d.Revenue, d.Orders, Average(d.Revenue, d.Orders))
                : new DailySales(date, 0m, 0, 0m))
            .ToList();

        var channels = Enum.GetValues<OrderChannel>()
            .Select(channel =>
            {
                var inChannel = orders.Where(o => o.Channel == channel).ToList();
                return new ChannelSales(channel.ToString(), inChannel.Sum(o => o.Subtotal), inChannel.Count);
            })
            .ToList();

        var lines = db.OrderItems.Where(i => i.Order!.Status != OrderStatus.Returned && i.Order.PlacedAtUtc >= fromUtc);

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
        var categories = (await db.Categories.OrderBy(c => c.Name).ToListAsync())
            .Select(c => new CategorySales(c.Id, c.Name, revenueByCategory.GetValueOrDefault(c.Id)))
            .OrderByDescending(c => c.Revenue)
            .ThenBy(c => c.Name)
            .ToList();

        var revenue = orders.Sum(o => o.Subtotal);
        return new SalesReport(
            days, from, to,
            new SalesTotals(revenue, orders.Count, Average(revenue, orders.Count)),
            daily,
            channels,
            topProducts.Select(p => new ProductSales(p.ProductId, names.GetValueOrDefault(p.ProductId, $"Product {p.ProductId}"), p.Revenue, p.Units)).ToList(),
            categories,
            calendar.UtcNow);
    }

    private static decimal Average(decimal revenue, int orders) =>
        orders == 0 ? 0m : Math.Round(revenue / orders, 2, MidpointRounding.AwayFromZero);
}

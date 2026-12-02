using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using CraftStore.Web.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace CraftStore.Tests;

/// <summary>
/// Ticket #32: the Reporting KPI and sales endpoints, over HTTP as a signed-in Manager, against a known set of Orders
/// and a fixed clock, so every expected figure can be worked out by hand below. The store is in America/Chicago
/// (UTC-6 in November): "now" is 2026-11-15 18:00 UTC = noon local, and the store's day began at 06:00 UTC.
/// </summary>
public class ReportingTests : IClassFixture<ReportingTests.ReportingFactory>
{
    public static readonly DateTimeOffset Now = new(2026, 11, 15, 18, 0, 0, TimeSpan.Zero);

    public sealed class ReportingFactory : CraftStoreWebApplicationFactory
    {
        public bool Seeded;

        protected override void ConfigureTestServices(IServiceCollection services) =>
            services.AddSingleton<TimeProvider>(new FixedClock(Now));
    }

    private sealed class FixedClock(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }

    private readonly ReportingFactory _factory;

    public ReportingTests(ReportingFactory factory)
    {
        _factory = factory;
        lock (factory)
        {
            if (factory.Seeded) return;
            factory.SeedAsync(db => { db.Orders.AddRange(KnownOrders()); return Task.CompletedTask; }).GetAwaiter().GetResult();
            factory.Seeded = true;
        }
    }

    private static DateTime Utc(int month, int day, int hour) => new(2026, month, day, hour, 0, 0, DateTimeKind.Utc);

    private static Order NewOrder(DateTime placedAtUtc, OrderChannel channel, params (int ProductId, int Qty, decimal Unit)[] lines)
    {
        var items = lines.Select(l => new OrderItem { ProductId = l.ProductId, ProductName = $"Product {l.ProductId}", UnitPrice = l.Unit, Quantity = l.Qty, LineTotal = l.Unit * l.Qty }).ToList();
        var subtotal = items.Sum(i => i.LineTotal);
        return new Order
        {
            ConfirmationCode = Web.Services.Orders.OrderConfirmationCode.New(),
            Channel = channel,
            Status = OrderStatus.Placed,
            PlacedAtUtc = placedAtUtc,
            ContactEmail = "report-test@example.com",
            ShipName = "Report Test",
            ShipAddressLine1 = "1 Main St",
            ShipCity = "Tuscaloosa",
            ShipState = "AL",
            ShipPostalCode = "35401",
            PaymentCardLast4 = "4242",
            Subtotal = subtotal,
            ShippingFee = 5.99m,           // shipping and tax are never revenue
            Tax = subtotal * 0.08m,
            Total = subtotal + 5.99m + subtotal * 0.08m,
            Items = items
        };
    }

    /// <summary>
    ///   #  placed (UTC)      store day  channel   lines                 counts in
    ///   1  Nov 15 15:00     Nov 15     Online    P1 2 x 50 = 100       today, 7, 30, 90
    ///   2  Nov 15 07:00     Nov 15     InStore   P2 1 x 40 =  40       today (1 AM local), 7, 30, 90
    ///   3  Nov 15 05:00     Nov 14     Online    P2 1 x 30 =  30       7, 30, 90 - same UTC date, but yesterday locally
    ///   4  Nov 15 16:00     Nov 15     Online    P3 1 x 500           nothing - Returned
    ///   5  Nov  9 18:00     Nov  9     InStore   P3 1 x 20 =  20       7, 30, 90 (first day of the 7-day range)
    ///   6  Nov  8 18:00     Nov  8     Online    P1 1 x 70 =  70       30, 90
    ///   7  Oct  6 18:00     Oct  6     Online    P3 1 x 200 = 200      90
    ///   8  Aug  7 18:00     Aug  7     Online    P1 1 x 999           nothing - older than 90 days
    /// </summary>
    private static IEnumerable<Order> KnownOrders()
    {
        yield return NewOrder(Utc(11, 15, 15), OrderChannel.Online, (1, 2, 50m));
        yield return NewOrder(Utc(11, 15, 7), OrderChannel.InStore, (2, 1, 40m));
        yield return NewOrder(Utc(11, 15, 5), OrderChannel.Online, (2, 1, 30m));
        var returned = NewOrder(Utc(11, 15, 16), OrderChannel.Online, (3, 1, 500m));
        returned.Status = OrderStatus.Returned;
        yield return returned;
        yield return NewOrder(Utc(11, 9, 18), OrderChannel.InStore, (3, 1, 20m));
        yield return NewOrder(Utc(11, 8, 18), OrderChannel.Online, (1, 1, 70m));
        yield return NewOrder(Utc(10, 6, 18), OrderChannel.Online, (3, 1, 200m));
        yield return NewOrder(Utc(8, 7, 18), OrderChannel.Online, (1, 1, 999m));
    }

    private async Task<HttpClient> ManagerAsync(CraftStoreWebApplicationFactory? factory = null)
    {
        var client = (factory ?? _factory).CreateBrowser();
        await client.LoginStaffAsync(StaffAuthTests.SeededManagerEmail, StaffAuthTests.SeededManagerPassword);
        return client;
    }

    private static async Task<JsonElement> GetJsonAsync(HttpClient client, string url)
    {
        var response = await client.GetAsync(url);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await response.Content.ReadFromJsonAsync<JsonElement>();
    }

    [Fact]
    public async Task Kpis_CountTodayInTheStoresTimeZoneAndLeaveOutReturnsTaxAndShipping()
    {
        var kpis = await GetJsonAsync(await ManagerAsync(), "/api/admin/reports/kpis");

        Assert.Equal(140m, kpis.GetProperty("revenueToday").GetDecimal());
        Assert.Equal(2, kpis.GetProperty("ordersToday").GetInt32());
        Assert.Equal("2026-11-15", kpis.GetProperty("today").GetString());
    }

    [Theory]
    [InlineData(7, 190, 4, 47.50, "2026-11-09")]
    [InlineData(30, 260, 5, 52.00, "2026-10-17")]
    [InlineData(90, 460, 6, 76.67, "2026-08-18")]
    public async Task Sales_TotalsHonorTheDayRange(int days, decimal revenue, int orders, decimal average, string from)
    {
        var sales = await GetJsonAsync(await ManagerAsync(), $"/api/admin/reports/sales?days={days}");

        Assert.Equal(days, sales.GetProperty("days").GetInt32());
        Assert.Equal(from, sales.GetProperty("from").GetString());
        Assert.Equal("2026-11-15", sales.GetProperty("to").GetString());
        var totals = sales.GetProperty("totals");
        Assert.Equal(revenue, totals.GetProperty("revenue").GetDecimal());
        Assert.Equal(orders, totals.GetProperty("orders").GetInt32());
        Assert.Equal(average, totals.GetProperty("averageOrderValue").GetDecimal());
        Assert.Equal(days, sales.GetProperty("daily").GetArrayLength());
    }

    [Fact]
    public async Task Sales_DailySeriesHasEveryStoreDayWithZerosOnQuietDays()
    {
        var sales = await GetJsonAsync(await ManagerAsync(), "/api/admin/reports/sales?days=7");

        var daily = sales.GetProperty("daily").EnumerateArray()
            .ToDictionary(d => d.GetProperty("date").GetString()!, d => (Revenue: d.GetProperty("revenue").GetDecimal(), Orders: d.GetProperty("orders").GetInt32(), Aov: d.GetProperty("averageOrderValue").GetDecimal()));

        Assert.Equal(["2026-11-09", "2026-11-10", "2026-11-11", "2026-11-12", "2026-11-13", "2026-11-14", "2026-11-15"], daily.Keys);
        Assert.Equal((140m, 2, 70m), daily["2026-11-15"]);
        Assert.Equal((30m, 1, 30m), daily["2026-11-14"]);   // order 3: Nov 15 in UTC, Nov 14 in the store
        Assert.Equal((20m, 1, 20m), daily["2026-11-09"]);
        Assert.Equal((0m, 0, 0m), daily["2026-11-12"]);
    }

    [Fact]
    public async Task Sales_SplitsOnlineAndInStore()
    {
        var sales = await GetJsonAsync(await ManagerAsync(), "/api/admin/reports/sales?days=7");

        var channels = sales.GetProperty("channels").EnumerateArray()
            .ToDictionary(c => c.GetProperty("channel").GetString()!, c => (Revenue: c.GetProperty("revenue").GetDecimal(), Orders: c.GetProperty("orders").GetInt32()));
        Assert.Equal((130m, 2), channels["Online"]);
        Assert.Equal((60m, 2), channels["InStore"]);
    }

    [Fact]
    public async Task Sales_RanksTopProductsByRevenueAndGroupsRevenueByCategory()
    {
        var client = await ManagerAsync();
        var sales = await GetJsonAsync(client, "/api/admin/reports/sales?days=7");

        var top = sales.GetProperty("topProducts").EnumerateArray()
            .Select(p => (Id: p.GetProperty("productId").GetInt32(), Revenue: p.GetProperty("revenue").GetDecimal(), Units: p.GetProperty("units").GetInt32()))
            .ToList();
        Assert.Equal([(1, 100m, 2), (2, 70m, 2), (3, 20m, 1)], top);   // the Returned 500 on Product 3 is not counted

        Dictionary<int, int> categoryOf = [];
        await _factory.SeedAsync(async db => categoryOf = await db.Products.Where(p => p.Id <= 3).ToDictionaryAsync(p => p.Id, p => p.CategoryId));
        var expected = new Dictionary<int, decimal>();
        foreach (var (id, revenue, _) in top)
            expected[categoryOf[id]] = expected.GetValueOrDefault(categoryOf[id]) + revenue;

        var categories = sales.GetProperty("categories").EnumerateArray().ToList();
        Assert.Equal(10, categories.Count);   // every Category is listed, zeros included
        foreach (var c in categories)
            Assert.Equal(expected.GetValueOrDefault(c.GetProperty("categoryId").GetInt32()), c.GetProperty("revenue").GetDecimal());
        Assert.Equal(190m, categories.Sum(c => c.GetProperty("revenue").GetDecimal()));
    }

    [Fact]
    public async Task ANewOrderShowsInTheNumbersOnTheNextRefresh()
    {
        using var factory = new ReportingFactory();   // its own database, so the shared known Orders stay as they are
        var client = await ManagerAsync(factory);
        var before = await GetJsonAsync(client, "/api/admin/reports/kpis");

        await factory.SeedAsync(db => { db.Orders.Add(NewOrder(Utc(11, 15, 17), OrderChannel.InStore, (4, 3, 5m))); return Task.CompletedTask; });

        var after = await GetJsonAsync(client, "/api/admin/reports/kpis");
        Assert.Equal(before.GetProperty("ordersToday").GetInt32() + 1, after.GetProperty("ordersToday").GetInt32());
        Assert.Equal(before.GetProperty("revenueToday").GetDecimal() + 15m, after.GetProperty("revenueToday").GetDecimal());
        var sales = await GetJsonAsync(client, "/api/admin/reports/sales?days=7");
        Assert.Contains(sales.GetProperty("topProducts").EnumerateArray(), p => p.GetProperty("productId").GetInt32() == 4);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(14)]
    [InlineData(365)]
    public async Task Sales_AnyOtherDayRangeIs400(int days)
    {
        var response = await (await ManagerAsync()).GetAsync($"/api/admin/reports/sales?days={days}");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Theory]
    [InlineData("/api/admin/reports/kpis")]
    [InlineData("/api/admin/reports/sales?days=30")]
    public async Task ACashierGets403AndAnonymousGets401(string url)
    {
        var cashier = _factory.CreateBrowser();
        await cashier.LoginStaffAsync(StaffAuthTests.SeededCashierEmail, StaffAuthTests.SeededCashierPassword);

        Assert.Equal(HttpStatusCode.Forbidden, (await cashier.GetAsync(url)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await _factory.CreateBrowser().GetAsync(url)).StatusCode);
    }

    // ---- Filters: custom date ranges, Channel and Category ----

    [Theory]
    [InlineData("2026-11-14", "2026-11-15", 2, 170, 3)]   // orders 1, 2 and 3 (3 is Nov 14 in the store)
    [InlineData("2026-11-14", "2026-11-14", 1, 30, 1)]    // order 3 only: the end date is inclusive, the next day is not
    [InlineData("2026-11-08", "2026-11-09", 2, 90, 2)]    // orders 5 and 6
    [InlineData("2026-08-07", "2026-08-07", 1, 999, 1)]   // order 8: older than 90 days, but a custom range reaches it
    public async Task Sales_CustomRangeCoversExactlyThoseStoreDays(string from, string to, int days, decimal revenue, int orders)
    {
        var sales = await GetJsonAsync(await ManagerAsync(), $"/api/admin/reports/sales?from={from}&to={to}");

        Assert.Equal(from, sales.GetProperty("from").GetString());
        Assert.Equal(to, sales.GetProperty("to").GetString());
        Assert.Equal(days, sales.GetProperty("days").GetInt32());
        Assert.Equal(days, sales.GetProperty("daily").GetArrayLength());
        Assert.Equal(revenue, sales.GetProperty("totals").GetProperty("revenue").GetDecimal());
        Assert.Equal(orders, sales.GetProperty("totals").GetProperty("orders").GetInt32());
    }

    [Fact]
    public async Task Sales_ChannelFilterKeepsOnlyThatChannel()
    {
        var sales = await GetJsonAsync(await ManagerAsync(), "/api/admin/reports/sales?days=7&channel=InStore");

        Assert.Equal("InStore", sales.GetProperty("channel").GetString());
        Assert.Equal(60m, sales.GetProperty("totals").GetProperty("revenue").GetDecimal());   // orders 2 and 5
        Assert.Equal(2, sales.GetProperty("totals").GetProperty("orders").GetInt32());
        var channels = sales.GetProperty("channels").EnumerateArray()
            .ToDictionary(c => c.GetProperty("channel").GetString()!, c => c.GetProperty("revenue").GetDecimal());
        Assert.Equal(0m, channels["Online"]);
        Assert.Equal(60m, channels["InStore"]);
        var top = sales.GetProperty("topProducts").EnumerateArray().Select(p => p.GetProperty("productId").GetInt32()).ToList();
        Assert.Equal([2, 3], top);   // P2 40, P3 20; P1 sold Online only
    }

    [Fact]
    public async Task Sales_ChannelIsCaseInsensitiveAndAllMeansNoFilter()
    {
        var client = await ManagerAsync();
        var lower = await GetJsonAsync(client, "/api/admin/reports/sales?days=7&channel=online");
        var all = await GetJsonAsync(client, "/api/admin/reports/sales?days=7&channel=All");

        Assert.Equal("Online", lower.GetProperty("channel").GetString());
        Assert.Equal(130m, lower.GetProperty("totals").GetProperty("revenue").GetDecimal());
        Assert.Equal(JsonValueKind.Null, all.GetProperty("channel").ValueKind);
        Assert.Equal(190m, all.GetProperty("totals").GetProperty("revenue").GetDecimal());
    }

    [Fact]
    public async Task Sales_CategoryFilterCountsOnlyThatCategorysLines()
    {
        var client = await ManagerAsync();
        Dictionary<int, int> categoryOf = [];
        await _factory.SeedAsync(async db => categoryOf = await db.Products.Where(p => p.Id <= 3).ToDictionaryAsync(p => p.Id, p => p.CategoryId));
        var category = categoryOf[1];

        // The 7-day lines: P1 100 (order 1), P2 40 (order 2), P2 30 (order 3), P3 20 (order 5); one line per Order.
        (int Product, decimal Amount)[] lines = [(1, 100m), (2, 40m), (2, 30m), (3, 20m)];
        var inCategory = lines.Where(l => categoryOf[l.Product] == category).ToList();

        var sales = await GetJsonAsync(client, $"/api/admin/reports/sales?days=7&categoryId={category}");

        Assert.Equal(category, sales.GetProperty("categoryId").GetInt32());
        Assert.Equal(inCategory.Sum(l => l.Amount), sales.GetProperty("totals").GetProperty("revenue").GetDecimal());
        Assert.Equal(inCategory.Count, sales.GetProperty("totals").GetProperty("orders").GetInt32());
        var categories = sales.GetProperty("categories").EnumerateArray().ToList();
        Assert.Equal(category, Assert.Single(categories).GetProperty("categoryId").GetInt32());
        Assert.All(sales.GetProperty("topProducts").EnumerateArray(), p => Assert.Equal(category, categoryOf[p.GetProperty("productId").GetInt32()]));
    }

    [Theory]
    [InlineData("from=2026-11-01")]                              // a range needs both ends
    [InlineData("to=2026-11-01")]
    [InlineData("from=2026-11-10&to=2026-11-09")]                // end before start
    [InlineData("from=2026-11-10&to=2026-11-16")]                // ends tomorrow, in the store's time zone
    [InlineData("from=2025-11-01&to=2026-11-15")]                // 380 days, over the 366-day limit
    [InlineData("days=30&from=2026-11-01&to=2026-11-15")]        // a preset and a custom range at once
    [InlineData("days=7&channel=Kiosk")]
    [InlineData("days=7&channel=0")]                             // enum numbers are not Channel names
    [InlineData("days=7&categoryId=0")]
    [InlineData("from=not-a-date&to=2026-11-15")]
    public async Task Sales_InvalidFiltersAre400(string query)
    {
        var response = await (await ManagerAsync()).GetAsync($"/api/admin/reports/sales?{query}");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Sales_TheLongestCustomRangeIsAllowed()
    {
        var sales = await GetJsonAsync(await ManagerAsync(), "/api/admin/reports/sales?from=2025-11-15&to=2026-11-15");

        Assert.Equal(366, sales.GetProperty("days").GetInt32());
        Assert.Equal(1459m, sales.GetProperty("totals").GetProperty("revenue").GetDecimal());   // every Order but the Returned one
    }

    [Fact]
    public async Task Filters_OfferTodayTheRangeLimitChannelsAndEveryCategory()
    {
        var filters = await GetJsonAsync(await ManagerAsync(), "/api/admin/reports/filters");

        Assert.Equal("2026-11-15", filters.GetProperty("today").GetString());
        Assert.Equal(366, filters.GetProperty("maxRangeDays").GetInt32());
        Assert.Equal([7, 30, 90], filters.GetProperty("presetDays").EnumerateArray().Select(d => d.GetInt32()));
        Assert.Equal(["Online", "InStore"], filters.GetProperty("channels").EnumerateArray().Select(c => c.GetString()));
        Assert.Equal(10, filters.GetProperty("categories").GetArrayLength());
        Assert.True(string.CompareOrdinal(filters.GetProperty("earliestOrderDate").GetString(), "2026-08-07") <= 0);
    }

    [Fact]
    public async Task Inventory_CategoryFilterNarrowsEveryFigure()
    {
        var client = await ManagerAsync();
        var all = await GetJsonAsync(client, "/api/admin/reports/inventory");
        var first = all.GetProperty("categories").EnumerateArray().First();
        var id = first.GetProperty("categoryId").GetInt32();

        var one = await GetJsonAsync(client, $"/api/admin/reports/inventory?categoryId={id}");

        Assert.Equal(id, one.GetProperty("categoryId").GetInt32());
        Assert.Equal(id, Assert.Single(one.GetProperty("categories").EnumerateArray()).GetProperty("categoryId").GetInt32());
        Assert.Equal(first.GetProperty("units").GetInt32(), one.GetProperty("totalUnits").GetInt32());
        Assert.Equal(first.GetProperty("value").GetDecimal(), one.GetProperty("totalStockValue").GetDecimal());
        var name = first.GetProperty("name").GetString();
        Assert.All(one.GetProperty("lowStock").EnumerateArray(), i => Assert.Equal(name, i.GetProperty("categoryName").GetString()));
        Assert.All(one.GetProperty("slowMovers").EnumerateArray(), i => Assert.Equal(name, i.GetProperty("categoryName").GetString()));
    }

    [Theory]
    [InlineData("/api/admin/reports/filters")]
    [InlineData("/api/admin/reports/inventory/export?format=csv")]
    public async Task NewReportEndpointsAreManagerOnly(string url)
    {
        var cashier = _factory.CreateBrowser();
        await cashier.LoginStaffAsync(StaffAuthTests.SeededCashierEmail, StaffAuthTests.SeededCashierPassword);

        Assert.Equal(HttpStatusCode.Forbidden, (await cashier.GetAsync(url)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await _factory.CreateBrowser().GetAsync(url)).StatusCode);
    }
}

using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using CraftStore.Web.Controllers.Admin;
using CraftStore.Web.Data;
using CraftStore.Web.Models;
using CraftStore.Web.Services.Inventory;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace CraftStore.Tests;

/// <summary>
/// Ticket #33: Reporting's inventory section and Low Stock tile, over HTTP as a signed-in Manager, with the same fixed
/// clock as ReportingTests (2026-11-15 noon, America/Chicago). Every test gets its own host and database, because
/// each one moves stock around and the figures cover the whole catalog.
/// </summary>
public class InventoryReportingTests
{
    private const string InventoryUrl = "/api/admin/reports/inventory";

    private static DateTime Utc(int month, int day, int hour) => new(2026, month, day, hour, 0, 0, DateTimeKind.Utc);

    private static async Task<HttpClient> ManagerAsync(CraftStoreWebApplicationFactory factory)
    {
        var client = factory.CreateBrowser();
        await client.LoginStaffAsync(StaffAuthTests.SeededManagerEmail, StaffAuthTests.SeededManagerPassword);
        return client;
    }

    private static async Task<JsonElement> GetJsonAsync(HttpClient client, string url)
    {
        var response = await client.GetAsync(url);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await response.Content.ReadFromJsonAsync<JsonElement>();
    }

    private static Task SetStockAsync(CraftStoreWebApplicationFactory factory, params (int Id, int Stock)[] stock) =>
        factory.SeedAsync(async db =>
        {
            foreach (var (id, qty) in stock)
                (await db.Products.SingleAsync(p => p.Id == id)).StockQuantity = qty;
        });

    private static Task AddSaleAsync(CraftStoreWebApplicationFactory factory, int productId, DateTime placedAtUtc, OrderStatus status = OrderStatus.Placed) =>
        factory.SeedAsync(db =>
        {
            db.Orders.Add(new Order
            {
                ConfirmationCode = Web.Services.Orders.OrderConfirmationCode.New(),
                Channel = OrderChannel.InStore,
                Status = status,
                PlacedAtUtc = placedAtUtc,
                ContactEmail = "inventory-test@example.com",
                ShipName = "Inventory Test",
                ShipAddressLine1 = "In-store purchase",
                ShipCity = "Tuscaloosa",
                ShipState = "AL",
                ShipPostalCode = "35401",
                PaymentCardLast4 = "4242",
                Subtotal = 10m,
                Total = 10.80m,
                Tax = 0.80m,
                Items = [new OrderItem { ProductId = productId, ProductName = "x", UnitPrice = 10m, Quantity = 1, LineTotal = 10m }]
            });
            return Task.CompletedTask;
        });

    private static async Task<List<Product>> ProductsAsync(CraftStoreWebApplicationFactory factory)
    {
        using var scope = factory.Services.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<CraftStoreDbContext>().Products.AsNoTracking().ToListAsync();
    }

    private static List<int> Ids(JsonElement inventory, string list) =>
        inventory.GetProperty(list).EnumerateArray().Select(i => i.GetProperty("productId").GetInt32()).ToList();

    [Fact]
    public async Task StockByCategoryAndTotalStockValueMatchTheCatalog()
    {
        using var factory = new ReportingTests.ReportingFactory();
        var inventory = await GetJsonAsync(await ManagerAsync(factory), InventoryUrl);
        var products = await ProductsAsync(factory);

        Assert.Equal(products.Sum(p => p.StockQuantity * p.Price), inventory.GetProperty("totalStockValue").GetDecimal());
        Assert.Equal(products.Sum(p => p.StockQuantity), inventory.GetProperty("totalUnits").GetInt32());

        var categories = inventory.GetProperty("categories").EnumerateArray().ToList();
        Assert.Equal(10, categories.Count);
        foreach (var c in categories)
        {
            var inCategory = products.Where(p => p.CategoryId == c.GetProperty("categoryId").GetInt32()).ToList();
            Assert.Equal(inCategory.Sum(p => p.StockQuantity), c.GetProperty("units").GetInt32());
            Assert.Equal(inCategory.Sum(p => p.StockQuantity * p.Price), c.GetProperty("value").GetDecimal());
            Assert.Equal(inCategory.Count, c.GetProperty("products").GetInt32());
        }
    }

    [Fact]
    public async Task LowStockListHasLowAndOutOfStockProductsFewestFirstWithPendingReorders()
    {
        using var factory = new ReportingTests.ReportingFactory();
        await SetStockAsync(factory, (50, 3), (51, 0), (52, LowStock.Threshold), (53, LowStock.Threshold + 1));
        await factory.SeedAsync(db =>
        {
            db.Reorders.Add(new Reorder { ProductId = 50, Quantity = 17, Status = ReorderStatus.Pending, CreatedAtUtc = Utc(11, 15, 9), CreatedByEmail = "manager@craftstore.test" });
            return Task.CompletedTask;
        });

        var inventory = await GetJsonAsync(await ManagerAsync(factory), InventoryUrl);
        var products = await ProductsAsync(factory);
        var items = inventory.GetProperty("lowStock").EnumerateArray().ToList();

        // Exactly the catalog's Low and Out Products...
        var expected = products.Where(p => LowStock.LevelOf(p.StockQuantity) != StockLevel.InStock).Select(p => p.Id).Order();
        Assert.Equal(expected, items.Select(i => i.GetProperty("productId").GetInt32()).Order());
        Assert.DoesNotContain(53, Ids(inventory, "lowStock"));

        // ...fewest units first...
        var stocks = items.Select(i => i.GetProperty("stockQuantity").GetInt32()).ToList();
        Assert.Equal(stocks.Order(), stocks);

        // ...each with its level, Aisle and Pending Reorder.
        JsonElement Item(int id) => items.Single(i => i.GetProperty("productId").GetInt32() == id);
        Assert.Equal("Low", Item(50).GetProperty("stockLevel").GetString());
        Assert.Equal(17, Item(50).GetProperty("pendingReorderQuantity").GetInt32());
        Assert.Equal("Out", Item(51).GetProperty("stockLevel").GetString());
        Assert.Equal(JsonValueKind.Null, Item(51).GetProperty("pendingReorderQuantity").ValueKind);
        Assert.Equal("Low", Item(52).GetProperty("stockLevel").GetString());
        Assert.False(string.IsNullOrEmpty(Item(52).GetProperty("aisle").GetString()));

        Assert.Equal(items.Count(i => i.GetProperty("stockLevel").GetString() == "Low"), inventory.GetProperty("lowStockCount").GetInt32());
        Assert.Equal(items.Count(i => i.GetProperty("stockLevel").GetString() == "Out"), inventory.GetProperty("outOfStockCount").GetInt32());
        Assert.Equal(LowStock.Threshold, inventory.GetProperty("lowStockThreshold").GetInt32());
    }

    [Fact]
    public async Task TheLowStockKpiTileAgreesWithTheInventorySection()
    {
        using var factory = new ReportingTests.ReportingFactory();
        await SetStockAsync(factory, (54, 1), (55, 0));
        var client = await ManagerAsync(factory);

        var kpis = await GetJsonAsync(client, "/api/admin/reports/kpis");
        var inventory = await GetJsonAsync(client, InventoryUrl);

        Assert.Equal(inventory.GetProperty("lowStockCount").GetInt32(), kpis.GetProperty("lowStockCount").GetInt32());
        Assert.Equal(inventory.GetProperty("outOfStockCount").GetInt32(), kpis.GetProperty("outOfStockCount").GetInt32());
        Assert.True(kpis.GetProperty("lowStockCount").GetInt32() >= 1);
        Assert.True(kpis.GetProperty("outOfStockCount").GetInt32() >= 1);
    }

    [Fact]
    public async Task SlowMoversAreInStockWithNoSaleInTheLast30StoreDays()
    {
        using var factory = new ReportingTests.ReportingFactory();
        await SetStockAsync(factory, (60, 10), (61, 10), (62, 0), (63, 10), (64, 10), (65, 10));
        await AddSaleAsync(factory, 60, Utc(11, 5, 18));                        // 10 days ago: not slow
        await AddSaleAsync(factory, 61, Utc(10, 6, 18));                        // 40 days ago: slow, last sold Oct 6
        await AddSaleAsync(factory, 63, Utc(11, 10, 18), OrderStatus.Returned); // only a returned sale: slow, never sold
        await AddSaleAsync(factory, 64, Utc(10, 17, 6));                        // Oct 17, 1 AM local: day 30 of 30, not slow
        await AddSaleAsync(factory, 65, Utc(10, 17, 4));                        // Oct 16, 11 PM local: just outside, slow
        // 62 is out of stock and never sold: not slow (nothing on the shelf).

        var inventory = await GetJsonAsync(await ManagerAsync(factory), InventoryUrl);
        var slow = inventory.GetProperty("slowMovers").EnumerateArray()
            .ToDictionary(s => s.GetProperty("productId").GetInt32(), s => s);

        Assert.Equal(30, inventory.GetProperty("slowMoverDays").GetInt32());
        Assert.DoesNotContain(60, slow.Keys);
        Assert.DoesNotContain(62, slow.Keys);
        Assert.DoesNotContain(64, slow.Keys);
        Assert.Equal("2026-10-06", slow[61].GetProperty("lastSoldOn").GetString());
        Assert.Equal(JsonValueKind.Null, slow[63].GetProperty("lastSoldOn").ValueKind);
        Assert.Equal("2026-10-16", slow[65].GetProperty("lastSoldOn").GetString());

        // Every slow mover is in stock, and every in-stock Product without a recent sale is one.
        var products = await ProductsAsync(factory);
        var soldRecently = new HashSet<int> { 60, 64 };
        var expected = products.Where(p => p.StockQuantity > 0 && !soldRecently.Contains(p.Id)).Select(p => p.Id).Order();
        Assert.Equal(expected, slow.Keys.Order());

        var price61 = products.Single(p => p.Id == 61).Price;
        Assert.Equal(10 * price61, slow[61].GetProperty("stockValue").GetDecimal());
        var values = slow.Values.Select(s => s.GetProperty("stockValue").GetDecimal()).ToList();
        Assert.Equal(values.OrderDescending(), inventory.GetProperty("slowMovers").EnumerateArray().Select(s => s.GetProperty("stockValue").GetDecimal()));
    }

    [Fact]
    public async Task AReorderReceivedOrASaleShowsOnTheNextRefresh()
    {
        using var factory = new ReportingTests.ReportingFactory();
        await SetStockAsync(factory, (70, 2));
        var client = await ManagerAsync(factory);
        var before = await GetJsonAsync(client, InventoryUrl);
        Assert.Contains(70, Ids(before, "lowStock"));
        Assert.Contains(70, Ids(before, "slowMovers"));

        // Restock: a Reorder of 20, received through the real endpoints.
        var token = (await client.GetFromJsonAsync<JsonElement>("/api/admin/me")).GetProperty("antiforgeryToken").GetString()!;
        async Task<JsonElement> PostAsync(string url, object? body = null)
        {
            var request = new HttpRequestMessage(HttpMethod.Post, url) { Content = body is null ? null : JsonContent.Create(body) };
            request.Headers.Add(AdminApiController.AntiforgeryHeaderName, token);
            var response = await client.SendAsync(request);
            Assert.True(response.IsSuccessStatusCode, $"{url}: {(int)response.StatusCode}");
            return await response.Content.ReadFromJsonAsync<JsonElement>();
        }
        var reorderId = (await PostAsync("/api/admin/products/70/reorders", new { quantity = 20 })).GetProperty("pendingReorder").GetProperty("id").GetInt32();
        await PostAsync($"/api/admin/reorders/{reorderId}/receive");

        var restocked = await GetJsonAsync(client, InventoryUrl);
        Assert.DoesNotContain(70, Ids(restocked, "lowStock"));
        Assert.Equal(before.GetProperty("totalUnits").GetInt32() + 20, restocked.GetProperty("totalUnits").GetInt32());

        // A sale today: one unit leaves the shelf and Product 70 is no longer a slow mover.
        await AddSaleAsync(factory, 70, Utc(11, 15, 17));
        await factory.SeedAsync(async db => (await db.Products.SingleAsync(p => p.Id == 70)).StockQuantity -= 1);

        var afterSale = await GetJsonAsync(client, InventoryUrl);
        Assert.Equal(restocked.GetProperty("totalUnits").GetInt32() - 1, afterSale.GetProperty("totalUnits").GetInt32());
        Assert.DoesNotContain(70, Ids(afterSale, "slowMovers"));
    }

    [Fact]
    public async Task ACashierGets403AndAnonymousGets401()
    {
        using var factory = new ReportingTests.ReportingFactory();
        var cashier = factory.CreateBrowser();
        await cashier.LoginStaffAsync(StaffAuthTests.SeededCashierEmail, StaffAuthTests.SeededCashierPassword);

        Assert.Equal(HttpStatusCode.Forbidden, (await cashier.GetAsync(InventoryUrl)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await factory.CreateBrowser().GetAsync(InventoryUrl)).StatusCode);
    }
}

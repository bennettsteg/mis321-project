using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using CraftStore.Web.Controllers.Admin;
using CraftStore.Web.Services.Inventory;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace CraftStore.Tests;

/// <summary>
/// Ticket #31: Reorders from the Products page, through the real endpoints as a signed-in Manager. Each test works on
/// its own Product id from the seeded catalog, because the factory (and its database) is shared by the class. The
/// database-level guarantees (the unique index, atomic receive under a concurrent sale) are in ReorderDatabaseTests.
/// </summary>
public class ReorderTests : IClassFixture<CraftStoreWebApplicationFactory>
{
    private readonly CraftStoreWebApplicationFactory _factory;

    public ReorderTests(CraftStoreWebApplicationFactory factory) => _factory = factory;

    private sealed record StaffClient(HttpClient Http, string Token);

    private async Task<StaffClient> SignInAsync(string email, string password)
    {
        var client = _factory.CreateBrowser();
        await client.LoginStaffAsync(email, password);
        var token = (await client.GetFromJsonAsync<JsonElement>("/api/admin/me")).GetProperty("antiforgeryToken").GetString()!;
        return new StaffClient(client, token);
    }

    private Task<StaffClient> ManagerAsync() => SignInAsync(StaffAuthTests.SeededManagerEmail, StaffAuthTests.SeededManagerPassword);

    private static Task<HttpResponseMessage> PostAsync(StaffClient staff, string url, object? body = null, bool withToken = true)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, url) { Content = body is null ? null : JsonContent.Create(body) };
        if (withToken)
            request.Headers.Add(AdminApiController.AntiforgeryHeaderName, staff.Token);
        return staff.Http.SendAsync(request);
    }

    private static Task<HttpResponseMessage> CreateAsync(StaffClient staff, int productId, object? quantity, bool withToken = true) =>
        PostAsync(staff, $"/api/admin/products/{productId}/reorders", new { quantity }, withToken);

    private static async Task<JsonElement> JsonAsync(HttpResponseMessage response) =>
        await response.Content.ReadFromJsonAsync<JsonElement>();

    private async Task<int> StockAsync(int productId)
    {
        using var scope = _factory.Services.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<Web.Data.CraftStoreDbContext>()
            .Products.Where(p => p.Id == productId).Select(p => p.StockQuantity).SingleAsync();
    }

    private static int PendingId(JsonElement product) => product.GetProperty("pendingReorder").GetProperty("id").GetInt32();

    [Fact]
    public async Task Create_MakesAPendingReorderShownOnTheProductAndLeavesStockAlone()
    {
        var manager = await ManagerAsync();
        var stockBefore = await StockAsync(31);

        var response = await CreateAsync(manager, 31, 12);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var product = await JsonAsync(response);
        Assert.Equal(31, product.GetProperty("id").GetInt32());
        Assert.Equal(12, product.GetProperty("pendingReorder").GetProperty("quantity").GetInt32());
        Assert.Equal(stockBefore, product.GetProperty("stockQuantity").GetInt32());
        Assert.Equal(stockBefore, await StockAsync(31));

        var listed = (await manager.Http.GetFromJsonAsync<JsonElement>("/api/admin/products"))
            .GetProperty("products").EnumerateArray().Single(p => p.GetProperty("id").GetInt32() == 31);
        Assert.Equal(12, listed.GetProperty("pendingReorder").GetProperty("quantity").GetInt32());
    }

    [Fact]
    public async Task Create_ASecondPendingReorderForTheSameProductIsRefused()
    {
        var manager = await ManagerAsync();
        Assert.Equal(HttpStatusCode.Created, (await CreateAsync(manager, 32, 5)).StatusCode);

        var second = await CreateAsync(manager, 32, 8);

        Assert.Equal(HttpStatusCode.Conflict, second.StatusCode);
        Assert.Equal(AdminReordersController.AlreadyPendingMessage, (await JsonAsync(second)).GetProperty("message").GetString());
    }

    [Fact]
    public async Task Receive_AddsTheQuantityToStockOnceAndClearsThePendingReorder()
    {
        var manager = await ManagerAsync();
        var stockBefore = await StockAsync(33);
        var reorderId = PendingId(await JsonAsync(await CreateAsync(manager, 33, 15)));

        var response = await PostAsync(manager, $"/api/admin/reorders/{reorderId}/receive");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var product = await JsonAsync(response);
        Assert.Equal(stockBefore + 15, product.GetProperty("stockQuantity").GetInt32());
        Assert.Equal(JsonValueKind.Null, product.GetProperty("pendingReorder").ValueKind);
        Assert.Equal(stockBefore + 15, await StockAsync(33));

        var again = await PostAsync(manager, $"/api/admin/reorders/{reorderId}/receive");
        Assert.Equal(HttpStatusCode.Conflict, again.StatusCode);
        Assert.Equal(AdminReordersController.NotPendingMessage, (await JsonAsync(again)).GetProperty("message").GetString());
        Assert.Equal(stockBefore + 15, await StockAsync(33));

        // Once received, the Product can be reordered again.
        Assert.Equal(HttpStatusCode.Created, (await CreateAsync(manager, 33, 3)).StatusCode);
    }

    [Fact]
    public async Task Cancel_EndsThePendingReorderWithoutTouchingStock()
    {
        var manager = await ManagerAsync();
        var stockBefore = await StockAsync(34);
        var reorderId = PendingId(await JsonAsync(await CreateAsync(manager, 34, 9)));

        var response = await PostAsync(manager, $"/api/admin/reorders/{reorderId}/cancel");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var product = await JsonAsync(response);
        Assert.Equal(JsonValueKind.Null, product.GetProperty("pendingReorder").ValueKind);
        Assert.Equal(stockBefore, await StockAsync(34));

        Assert.Equal(HttpStatusCode.Conflict, (await PostAsync(manager, $"/api/admin/reorders/{reorderId}/receive")).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await PostAsync(manager, $"/api/admin/reorders/{reorderId}/cancel")).StatusCode);
        Assert.Equal(stockBefore, await StockAsync(34));
        Assert.Equal(HttpStatusCode.Created, (await CreateAsync(manager, 34, 2)).StatusCode);
    }

    [Fact]
    public async Task List_SuggestsAReorderQuantityForEveryProduct()
    {
        var manager = await ManagerAsync();

        var products = (await manager.Http.GetFromJsonAsync<JsonElement>("/api/admin/products")).GetProperty("products").EnumerateArray();

        Assert.All(products, p => Assert.Equal(
            ReorderService.SuggestedQuantity(p.GetProperty("stockQuantity").GetInt32()),
            p.GetProperty("suggestedReorderQuantity").GetInt32()));
    }

    [Theory]
    [InlineData(0, LowStock.Threshold * 4)]
    [InlineData(3, LowStock.Threshold * 4 - 3)]
    [InlineData(500, LowStock.Threshold * 2)]
    public void SuggestedQuantity_TopsStockUpButNeverSuggestsTooFew(int stock, int expected) =>
        Assert.Equal(expected, ReorderService.SuggestedQuantity(stock));

    [Theory]
    [InlineData(0)]
    [InlineData(-4)]
    [InlineData(10_001)]
    [InlineData(null)]
    public async Task Create_AnInvalidQuantityIs400AndCreatesNothing(int? quantity)
    {
        var manager = await ManagerAsync();

        var response = await CreateAsync(manager, 35, quantity);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains((await JsonAsync(response)).GetProperty("errors").EnumerateObject(),
            e => e.Name.TrimStart('$', '.').Equals("Quantity", StringComparison.OrdinalIgnoreCase));
        Assert.Equal(HttpStatusCode.Created, (await CreateAsync(manager, 35, 1)).StatusCode);   // nothing was pending
        // Leave Product 35 clean for the next case.
        var pending = (await manager.Http.GetFromJsonAsync<JsonElement>("/api/admin/products"))
            .GetProperty("products").EnumerateArray().Single(p => p.GetProperty("id").GetInt32() == 35);
        await PostAsync(manager, $"/api/admin/reorders/{PendingId(pending)}/cancel");
    }

    [Fact]
    public async Task UnknownProductOrReorderIs404()
    {
        var manager = await ManagerAsync();

        Assert.Equal(HttpStatusCode.NotFound, (await CreateAsync(manager, 99999, 5)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await PostAsync(manager, "/api/admin/reorders/99999/receive")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await PostAsync(manager, "/api/admin/reorders/99999/cancel")).StatusCode);
    }

    [Fact]
    public async Task ACashierGets403FromEveryReorderEndpoint()
    {
        var manager = await ManagerAsync();
        var reorderId = PendingId(await JsonAsync(await CreateAsync(manager, 36, 4)));
        var stockBefore = await StockAsync(36);
        var cashier = await SignInAsync(StaffAuthTests.SeededCashierEmail, StaffAuthTests.SeededCashierPassword);

        Assert.Equal(HttpStatusCode.Forbidden, (await CreateAsync(cashier, 37, 4)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await PostAsync(cashier, $"/api/admin/reorders/{reorderId}/receive")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await PostAsync(cashier, $"/api/admin/reorders/{reorderId}/cancel")).StatusCode);
        Assert.Equal(stockBefore, await StockAsync(36));
    }

    [Fact]
    public async Task AnonymousGets401()
    {
        var client = _factory.CreateBrowser();

        Assert.Equal(HttpStatusCode.Unauthorized, (await client.PostAsJsonAsync("/api/admin/products/38/reorders", new { quantity = 3 })).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.PostAsync("/api/admin/reorders/1/receive", null)).StatusCode);
    }

    [Fact]
    public async Task EveryReorderEndpointRequiresTheAntiforgeryHeader()
    {
        var manager = await ManagerAsync();
        var reorderId = PendingId(await JsonAsync(await CreateAsync(manager, 39, 6)));
        var stockBefore = await StockAsync(39);

        Assert.Equal(HttpStatusCode.BadRequest, (await CreateAsync(manager, 40, 6, withToken: false)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await PostAsync(manager, $"/api/admin/reorders/{reorderId}/receive", withToken: false)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await PostAsync(manager, $"/api/admin/reorders/{reorderId}/cancel", withToken: false)).StatusCode);
        Assert.Equal(stockBefore, await StockAsync(39));
        Assert.Equal(HttpStatusCode.Created, (await CreateAsync(manager, 40, 6)).StatusCode);   // the token-less one created nothing
    }
}

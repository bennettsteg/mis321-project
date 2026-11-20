using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using CraftStore.Web.Controllers.Admin;
using CraftStore.Web.Data;
using CraftStore.Web.Models;
using CraftStore.Web.Services.Inventory;
using CraftStore.Web.Services.Products;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace CraftStore.Tests;

/// <summary>
/// Ticket #30: the Products page's list and edit endpoints, driven over HTTP as a signed-in Manager (or Cashier, to show
/// they're refused). The standard 100-Product catalog is seeded by the dev host, and each test edits its own Product
/// id, since the factory (and its database) is shared by the class.
/// </summary>
public class ProductAdminTests : IClassFixture<ProductAdminTests.LoggingFactory>
{
    public sealed class LoggingFactory : CraftStoreWebApplicationFactory
    {
        public CapturingLoggerProvider Logs { get; } = new();

        protected override void ConfigureTestServices(IServiceCollection services) =>
            services.AddSingleton<ILoggerProvider>(Logs);
    }

    private const string ListUrl = "/api/admin/products";
    private readonly LoggingFactory _factory;

    public ProductAdminTests(LoggingFactory factory) => _factory = factory;

    private sealed record StaffClient(HttpClient Http, string Token);

    private async Task<StaffClient> SignInAsync(string email, string password)
    {
        var client = _factory.CreateBrowser();
        await client.LoginStaffAsync(email, password);
        var token = (await client.GetFromJsonAsync<JsonElement>("/api/admin/me")).GetProperty("antiforgeryToken").GetString()!;
        return new StaffClient(client, token);
    }

    private Task<StaffClient> ManagerAsync() => SignInAsync(StaffAuthTests.SeededManagerEmail, StaffAuthTests.SeededManagerPassword);
    private Task<StaffClient> CashierAsync() => SignInAsync(StaffAuthTests.SeededCashierEmail, StaffAuthTests.SeededCashierPassword);

    private static Task<HttpResponseMessage> PutAsync(StaffClient staff, int id, object body, bool withToken = true)
    {
        var request = new HttpRequestMessage(HttpMethod.Put, $"{ListUrl}/{id}") { Content = JsonContent.Create(body) };
        if (withToken)
            request.Headers.Add(AdminApiController.AntiforgeryHeaderName, staff.Token);
        return staff.Http.SendAsync(request);
    }

    private async Task<Product> ProductAsync(int id)
    {
        using var scope = _factory.Services.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<Web.Data.CraftStoreDbContext>()
            .Products.AsNoTracking().SingleAsync(p => p.Id == id);
    }

    /// <summary>An edit body that keeps every field as it is, with overrides applied on top.</summary>
    private static Dictionary<string, object?> EditOf(Product p, params (string Key, object? Value)[] overrides)
    {
        var body = new Dictionary<string, object?>
        {
            ["name"] = p.Name,
            ["description"] = p.Description,
            ["brand"] = p.Brand,
            ["price"] = p.Price,
            ["categoryId"] = p.CategoryId,
            ["aisle"] = p.Aisle,
            ["featured"] = p.Featured,
            ["version"] = p.Version
        };
        foreach (var (key, value) in overrides)
            body[key] = value;
        return body;
    }

    // ---- list ----

    [Fact]
    public async Task List_ReturnsEveryProductWithStockLevelVersionCategoriesAndThreshold()
    {
        var manager = await ManagerAsync();

        var response = await manager.Http.GetAsync(ListUrl);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        var products = body.GetProperty("products").EnumerateArray().ToList();
        Assert.Equal(100, products.Count);
        Assert.Equal(10, body.GetProperty("categories").GetArrayLength());
        Assert.Equal(LowStock.Threshold, body.GetProperty("lowStockThreshold").GetInt32());

        foreach (var p in products)
        {
            var stock = p.GetProperty("stockQuantity").GetInt32();
            Assert.Equal(LowStock.LevelOf(stock).ToString(), p.GetProperty("stockLevel").GetString());
            Assert.False(string.IsNullOrEmpty(p.GetProperty("categoryName").GetString()));
            Assert.True(p.TryGetProperty("version", out _));
        }
        Assert.Contains(products, p => p.GetProperty("stockLevel").GetString() == "Out");
    }

    [Theory]
    [InlineData(0, StockLevel.Out)]
    [InlineData(1, StockLevel.Low)]
    [InlineData(LowStock.Threshold, StockLevel.Low)]
    [InlineData(LowStock.Threshold + 1, StockLevel.InStock)]
    public void LowStock_UsesTheSingleStoreWideThreshold(int stock, StockLevel expected) =>
        Assert.Equal(expected, LowStock.LevelOf(stock));

    // ---- edit ----

    [Fact]
    public async Task Edit_SavesEveryEditableFieldAndBumpsTheVersion()
    {
        var manager = await ManagerAsync();
        var before = await ProductAsync(11);
        var newCategory = before.CategoryId == 1 ? 2 : 1;

        var response = await PutAsync(manager, 11, EditOf(before,
            ("name", "  Renamed Watercolor Pad  "), ("description", "A new description."), ("brand", "New Brand"),
            ("price", 23.45m), ("categoryId", newCategory), ("aisle", "Aisle 12"), ("featured", !before.Featured)));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var saved = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("Renamed Watercolor Pad", saved.GetProperty("name").GetString());
        Assert.Equal(before.Version + 1, saved.GetProperty("version").GetInt32());

        var after = await ProductAsync(11);
        Assert.Equal("Renamed Watercolor Pad", after.Name);
        Assert.Equal("A new description.", after.Description);
        Assert.Equal("New Brand", after.Brand);
        Assert.Equal(23.45m, after.Price);
        Assert.Equal(newCategory, after.CategoryId);
        Assert.Equal("Aisle 12", after.Aisle);
        Assert.Equal(!before.Featured, after.Featured);
        Assert.Equal(before.StockQuantity, after.StockQuantity);
    }

    [Fact]
    public async Task Edit_ShowsOnTheStorefrontAndInWhatTheChatAssistantReports()
    {
        var manager = await ManagerAsync();
        var before = await ProductAsync(12);

        var response = await PutAsync(manager, 12, EditOf(before, ("name", "Storefront Visible Glitter Glue"), ("aisle", "Aisle 42")));
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var page = await _factory.CreateBrowser().GetStringAsync("/Products/12");
        Assert.Contains("Storefront Visible Glitter Glue", page);
        Assert.Contains("Aisle 42", page);

        // ProductsTool itself is exercised against a real relational provider in ProductsToolTests (it authors
        // raw SQL, which the EF InMemory provider backing this factory can't run) - here we only need to confirm
        // the edit landed in the same CraftStoreDbContext/database the chat tools read from.
        using var scope = _factory.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<CraftStoreDbContext>();
        var product = await context.Products.SingleAsync(p => p.Name == "Storefront Visible Glitter Glue");
        Assert.Equal("Aisle 42", product.Aisle);
    }

    [Fact]
    public async Task Edit_IgnoresAStockValueInTheBody()
    {
        var manager = await ManagerAsync();
        var before = await ProductAsync(13);

        var response = await PutAsync(manager, 13, EditOf(before, ("aisle", "Aisle 13B"), ("stockQuantity", before.StockQuantity + 500)));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var after = await ProductAsync(13);
        Assert.Equal("Aisle 13B", after.Aisle);
        Assert.Equal(before.StockQuantity, after.StockQuantity);
    }

    [Fact]
    public async Task Edit_AStaleVersionIsAConflictAndOverwritesNothing()
    {
        var first = await ManagerAsync();
        var second = await ManagerAsync();
        var opened = await ProductAsync(14);   // both Managers open the same copy

        var firstSave = await PutAsync(first, 14, EditOf(opened, ("price", 9.99m)));
        Assert.Equal(HttpStatusCode.OK, firstSave.StatusCode);

        var staleSave = await PutAsync(second, 14, EditOf(opened, ("price", 1.23m), ("name", "Stale Name")));

        Assert.Equal(HttpStatusCode.Conflict, staleSave.StatusCode);
        var body = await staleSave.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(AdminProductsController.ConflictMessage, body.GetProperty("message").GetString());

        var after = await ProductAsync(14);
        Assert.Equal(9.99m, after.Price);
        Assert.Equal(opened.Name, after.Name);
        Assert.Equal(opened.Version + 1, after.Version);
    }

    [Fact]
    public async Task Edit_ASaleBetweenOpeningAndSavingIsNotAConflict()
    {
        var manager = await ManagerAsync();
        var opened = await ProductAsync(15);
        await _factory.SeedAsync(async db => (await db.Products.SingleAsync(p => p.Id == 15)).StockQuantity += 3);

        var response = await PutAsync(manager, 15, EditOf(opened, ("aisle", "Aisle 15C")));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var after = await ProductAsync(15);
        Assert.Equal("Aisle 15C", after.Aisle);
        Assert.Equal(opened.StockQuantity + 3, after.StockQuantity);
    }

    [Theory]
    [InlineData("name", "", "Name")]
    [InlineData("name", "   ", "Name")]
    [InlineData("brand", null, "Brand")]
    [InlineData("aisle", "", "Aisle")]
    [InlineData("description", "", "Description")]
    [InlineData("price", 0, "Price")]
    [InlineData("price", -4.5, "Price")]
    [InlineData("price", 12.345, "Price")]
    [InlineData("price", null, "Price")]
    [InlineData("categoryId", 9999, "CategoryId")]
    public async Task Edit_InvalidInputIsRejectedWithAFieldMessageAndChangesNothing(string field, object? value, string errorKey)
    {
        var manager = await ManagerAsync();
        var before = await ProductAsync(16);

        var response = await PutAsync(manager, 16, EditOf(before, (field, value), ("aisle", field == "aisle" ? value : "Aisle 16Z")));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var errors = (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("errors");
        var match = errors.EnumerateObject().FirstOrDefault(e => e.Name.TrimStart('$', '.').Equals(errorKey, StringComparison.OrdinalIgnoreCase));
        Assert.True(match.Value.ValueKind == JsonValueKind.Array, $"No error for {errorKey}: {errors}");
        Assert.False(string.IsNullOrWhiteSpace(match.Value[0].GetString()));

        var after = await ProductAsync(16);
        Assert.Equal(before.Aisle, after.Aisle);
        Assert.Equal(before.Version, after.Version);
    }

    [Fact]
    public async Task Edit_AnUnknownProductIs404()
    {
        var manager = await ManagerAsync();
        var any = await ProductAsync(17);

        Assert.Equal(HttpStatusCode.NotFound, (await PutAsync(manager, 99999, EditOf(any))).StatusCode);
    }

    [Fact]
    public async Task Edit_WritesOneLogLineWithWhoWhatOldAndNewValues()
    {
        var manager = await ManagerAsync();
        var before = await ProductAsync(18);

        var response = await PutAsync(manager, 18, EditOf(before, ("price", 31.5m), ("aisle", "Aisle 18Q")));
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var lines = _factory.Logs.Entries
            .Where(e => e.Category == typeof(ProductAdminService).FullName && e.Message.StartsWith("Product 18 edited"))
            .Select(e => e.Message)
            .ToList();
        var line = Assert.Single(lines);
        Assert.Contains(StaffAuthTests.SeededManagerEmail, line);
        Assert.Contains($"Price: {before.Price:0.00} -> 31.50", line);
        Assert.Contains($"Aisle: \"{before.Aisle}\" -> \"Aisle 18Q\"", line);
        Assert.DoesNotContain("Name:", line);   // unchanged fields are not listed
    }

    // ---- access ----

    [Fact]
    public async Task Endpoints_ACashierGets403()
    {
        var cashier = await CashierAsync();
        var any = await ProductAsync(19);

        Assert.Equal(HttpStatusCode.Forbidden, (await cashier.Http.GetAsync(ListUrl)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await PutAsync(cashier, 19, EditOf(any, ("name", "Cashier Edit")))).StatusCode);
        Assert.Equal(any.Name, (await ProductAsync(19)).Name);
    }

    [Fact]
    public async Task Endpoints_AnonymousGets401()
    {
        var client = _factory.CreateBrowser();

        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync(ListUrl)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.PutAsJsonAsync($"{ListUrl}/20", new { name = "x" })).StatusCode);
    }

    [Fact]
    public async Task Edit_RequiresTheAntiforgeryHeader()
    {
        var manager = await ManagerAsync();
        var before = await ProductAsync(20);

        var response = await PutAsync(manager, 20, EditOf(before, ("aisle", "Aisle 20X")), withToken: false);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(before.Aisle, (await ProductAsync(20)).Aisle);
    }
}

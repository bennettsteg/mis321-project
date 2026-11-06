using System.Net;

namespace CraftStore.Tests;

/// <summary>Prices and stock are read fresh when the Cart is shown, and quantities never exceed stock.</summary>
public class CartFreshnessAndStockTests : CartTestBase
{
    public CartFreshnessAndStockTests(CraftStoreWebApplicationFactory factory) : base(factory)
    {
    }

    private static async Task<string> FollowAsync(HttpClient client, HttpResponseMessage redirect)
    {
        Assert.Equal(HttpStatusCode.Redirect, redirect.StatusCode);
        var response = await client.GetAsync(redirect.Headers.Location);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return WebUtility.HtmlDecode(await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Cart_ShowsTheProductsCurrentPrice_NotThePriceWhenItWasAdded()
    {
        var id = await SeedProductAsync("Repriced Brush", 10m, stock: 20);
        var browser = _factory.CreateBrowser();
        await AddAsync(browser, id);
        await SetQuantityAsync(browser, id, 3);

        await ChangeProductAsync(id, p => p.Price = 12.40m);

        var html = await CartPageAsync(browser);
        Assert.Contains("$12.40", html);
        Assert.Contains("$37.20", html);      // 3 x 12.40: line total and subtotal
        Assert.DoesNotContain("$10.00", html);
        Assert.DoesNotContain("$30.00", html);
    }

    [Fact]
    public async Task Cart_WhenStockDropsBelowTheQuantity_ShowsTheReducedQuantityAndExplainsWhy()
    {
        var id = await SeedProductAsync("Shrinking Stock Glue", 5m, stock: 10);
        var browser = _factory.CreateBrowser();
        await AddAsync(browser, id);
        await SetQuantityAsync(browser, id, 6);

        await ChangeProductAsync(id, p => p.StockQuantity = 2);

        var html = await CartPageAsync(browser);
        Assert.Equal(2, Quantities(html)[id]);
        Assert.Contains("Only 2 in stock", html);
        Assert.Contains("$10.00", html);   // 2 x 5.00
    }

    [Fact]
    public async Task Cart_WhenAProductSellsOut_MarksTheLineOutOfStockAndLeavesItOutOfTheSubtotal()
    {
        var keep = await SeedProductAsync("Still Here", 4m, stock: 10);
        var gone = await SeedProductAsync("Sold Out Thread", 100m, stock: 10);
        var browser = _factory.CreateBrowser();
        await AddAsync(browser, keep);
        await AddAsync(browser, gone);

        await ChangeProductAsync(gone, p => p.StockQuantity = 0);

        var html = await CartPageAsync(browser);
        Assert.Equal(0, Quantities(html)[gone]);
        Assert.Contains("Out of stock", html);
        Assert.Contains("$4.00", html);
        Assert.DoesNotContain("$104.00", html);
        Assert.Contains("top-bar__cart-count\">1<", html);   // header counts only what can be bought
    }

    [Fact]
    public async Task Add_BeyondStock_CapsTheQuantityAndSaysSo()
    {
        var id = await SeedProductAsync("Limited Edition Ink", 8m, stock: 3);
        var browser = _factory.CreateBrowser();
        string html = "";

        for (var i = 0; i < 4; i++)
            html = await FollowAsync(browser, await AddAsync(browser, id));

        Assert.Equal(3, Quantities(await CartPageAsync(browser))[id]);
        Assert.Contains("Only 3 of Limited Edition Ink available", html);
    }

    [Fact]
    public async Task Update_BeyondStock_CapsTheQuantityAndSaysSo()
    {
        var id = await SeedProductAsync("Scarce Canvas", 8m, stock: 4);
        var browser = _factory.CreateBrowser();
        await AddAsync(browser, id);

        var html = await FollowAsync(browser, await SetQuantityAsync(browser, id, 99));

        Assert.Equal(4, Quantities(html)[id]);
        Assert.Contains("Only 4 of Scarce Canvas available", html);
    }

    [Fact]
    public async Task Add_AnOutOfStockProduct_LeavesTheCartEmptyAndSaysSo()
    {
        var id = await SeedProductAsync("Gone Glitter", 3m, stock: 0);
        var browser = _factory.CreateBrowser();

        var html = await FollowAsync(browser, await AddAsync(browser, id));

        Assert.Empty(Quantities(await CartPageAsync(browser)));
        Assert.Contains("out of stock", html);
    }

    [Fact]
    public async Task Add_AnUnknownProduct_LeavesTheCartEmptyAndSaysSo()
    {
        var browser = _factory.CreateBrowser();

        var html = await FollowAsync(browser, await AddAsync(browser, 987654));

        Assert.Empty(Quantities(await CartPageAsync(browser)));
        Assert.Contains("no longer available", html);
    }

    [Fact]
    public async Task CartLink_InTheHeaderShowsTheNumberOfItems()
    {
        var id = await SeedProductAsync("Counted Clay", 3m, stock: 20);
        var browser = _factory.CreateBrowser();
        var empty = WebUtility.HtmlDecode(await (await browser.GetAsync("/")).Content.ReadAsStringAsync());

        await AddAsync(browser, id);
        await SetQuantityAsync(browser, id, 3);

        var home = WebUtility.HtmlDecode(await (await browser.GetAsync("/")).Content.ReadAsStringAsync());
        Assert.Contains("top-bar__cart-count\">0<", empty);
        Assert.Contains("top-bar__cart-count\">3<", home);
        Assert.Contains("href=\"/Cart\"", home);
    }

    [Fact]
    public async Task CatalogAddForms_PostBackToTheSameFilteredView()
    {
        var browser = _factory.CreateBrowser();
        var catalogUrl = "/SearchResults?categoryId=2&inStockOnly=true";

        var page = WebUtility.HtmlDecode(await (await browser.GetAsync(catalogUrl)).Content.ReadAsStringAsync());
        var response = await AddAsync(browser, productId: 4, returnUrl: catalogUrl);

        Assert.Contains("name=\"returnUrl\" value=\"" + catalogUrl + "\"", page);
        Assert.Equal(catalogUrl, response.Headers.Location!.OriginalString);
    }

    [Fact]
    public async Task CatalogAddForm_IsNotOfferedForOutOfStockProducts()
    {
        var inStockId = await SeedProductAsync("Available Awl", 4m, stock: 5);
        var outOfStockId = await SeedProductAsync("Depleted Dowel", 4m, stock: 0);

        // Filtered to this test's own $4.00 Products so the assertion isn't at the mercy of which page of the
        // (now paginated, ticket #17) catalog these two land on among everything else seeded in this fixture.
        var page = WebUtility.HtmlDecode(await (await _factory.CreateBrowser().GetAsync("/SearchResults?minPrice=4&maxPrice=4")).Content.ReadAsStringAsync());

        Assert.Contains($"name=\"productId\" value=\"{inStockId}\"", page);
        Assert.DoesNotContain($"name=\"productId\" value=\"{outOfStockId}\"", page);
    }

    [Fact]
    public async Task Add_IgnoresAReturnUrlThatLeavesTheSite()
    {
        var id = await SeedProductAsync("Open Redirect Pen", 3m, stock: 20);

        var response = await AddAsync(_factory.CreateBrowser(), id, returnUrl: "https://evil.example/phish");

        Assert.Equal("/Cart", response.Headers.Location!.OriginalString);
    }
}

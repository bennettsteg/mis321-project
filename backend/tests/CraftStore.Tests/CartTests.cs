using System.Net;
using System.Text.RegularExpressions;
using CraftStore.Web.Models;

namespace CraftStore.Tests;

/// <summary>
/// Cart behavior through the real Razor pages: plain POST forms (antiforgery, post/redirect/get) and the
/// HttpOnly token cookie that identifies a Guest. Each test arranges its own products so tests never share stock.
/// </summary>
public class CartTests : IClassFixture<CraftStoreWebApplicationFactory>
{
    private const string CartCookieName = "CraftStore.Cart";
    private static int _nextProductId = 1000;

    private readonly CraftStoreWebApplicationFactory _factory;

    public CartTests(CraftStoreWebApplicationFactory factory) => _factory = factory;

    private async Task<int> SeedProductAsync(string name, decimal price, int stock)
    {
        var id = Interlocked.Increment(ref _nextProductId);
        await _factory.SeedAsync(db =>
        {
            db.Products.Add(new Product { Id = id, Name = name, Price = price, CategoryId = 1, Aisle = "Aisle 5", StockQuantity = stock });
            return Task.CompletedTask;
        });
        return id;
    }

    private Task ChangeProductAsync(int id, Action<Product> change) =>
        _factory.SeedAsync(async db => change((await db.Products.FindAsync(id))!));

    private static Task<HttpResponseMessage> AddAsync(HttpClient client, int productId, string? returnUrl = null)
    {
        var fields = new Dictionary<string, string> { ["productId"] = productId.ToString() };
        if (returnUrl is not null) fields["returnUrl"] = returnUrl;
        return client.SubmitFormAsync("/Catalog", fields, "/Cart?handler=Add");
    }

    private static Task<HttpResponseMessage> SetQuantityAsync(HttpClient client, int productId, int quantity) =>
        client.SubmitFormAsync("/Cart", new Dictionary<string, string>
        {
            ["productId"] = productId.ToString(),
            ["quantity"] = quantity.ToString()
        }, "/Cart?handler=Update");

    private static Task<HttpResponseMessage> RemoveAsync(HttpClient client, int productId) =>
        client.SubmitFormAsync("/Cart", new Dictionary<string, string> { ["productId"] = productId.ToString() }, "/Cart?handler=Remove");

    private static async Task<string> CartPageAsync(HttpClient client)
    {
        var response = await client.GetAsync("/Cart");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return WebUtility.HtmlDecode(await response.Content.ReadAsStringAsync());
    }

    /// <summary>Quantities per product id as rendered on the Cart page.</summary>
    private static Dictionary<int, int> Quantities(string cartHtml) =>
        Regex.Matches(cartHtml, @"data-product-id=""(\d+)""\s+data-quantity=""(\d+)""")
            .ToDictionary(m => int.Parse(m.Groups[1].Value), m => int.Parse(m.Groups[2].Value));

    private static string CartToken(HttpResponseMessage response)
    {
        var header = response.SetCookieHeaders().Single(c => c.StartsWith(CartCookieName + "="));
        return header[(CartCookieName.Length + 1)..].Split(';')[0];
    }

    /// <summary>A bare client that sends exactly the given cart cookie: a browser restarted with the cookie still in its jar.</summary>
    private async Task<string> CartPageWithTokenAsync(string token)
    {
        var client = _factory.CreateClient(new Microsoft.AspNetCore.Mvc.Testing.WebApplicationFactoryClientOptions
        {
            BaseAddress = new Uri("https://localhost"),
            AllowAutoRedirect = false,
            HandleCookies = false
        });
        var request = new HttpRequestMessage(HttpMethod.Get, "/Cart");
        request.Headers.Add("Cookie", $"{CartCookieName}={token}");
        var response = await client.SendAsync(request);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return WebUtility.HtmlDecode(await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Guest_AddFromCatalog_ListsTheLineWithCurrentPriceAndSubtotal()
    {
        var id = await SeedProductAsync("Gel Pen Set", 12.50m, stock: 20);
        var browser = _factory.CreateBrowser();

        var added = await AddAsync(browser, id);
        await AddAsync(browser, id);

        Assert.Equal(HttpStatusCode.Redirect, added.StatusCode);
        var html = await CartPageAsync(browser);
        Assert.Contains("Gel Pen Set", html);
        Assert.Equal(2, Quantities(html)[id]);
        Assert.Contains("$12.50", html);   // unit price
        Assert.Contains("$25.00", html);   // line total and subtotal
    }

    [Fact]
    public async Task Guest_FirstAdd_IssuesAnOpaqueHttpOnlySecureLaxCookieValidForThirtyDays()
    {
        var id = await SeedProductAsync("Cookie Test Pen", 3m, stock: 20);

        var response = await AddAsync(_factory.CreateBrowser(), id);

        var header = response.SetCookieHeaders().Single(c => c.StartsWith(CartCookieName + "="));
        Assert.Contains("httponly", header, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("secure", header, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("samesite=lax", header, StringComparison.OrdinalIgnoreCase);
        Assert.True(CartToken(response).Length >= 32, "The token should be long and random, not a guessable id.");
        var expires = DateTimeOffset.Parse(Regex.Match(header, @"expires=([^;]+)", RegexOptions.IgnoreCase).Groups[1].Value);
        Assert.InRange((expires - DateTimeOffset.UtcNow).TotalDays, 29, 31);
    }

    [Fact]
    public async Task Guest_Cart_SurvivesABrowserRestartThatKeepsTheCookie()
    {
        var id = await SeedProductAsync("Restart Pen", 4m, stock: 20);
        var token = CartToken(await AddAsync(_factory.CreateBrowser(), id));

        var html = await CartPageWithTokenAsync(token);

        Assert.Equal(1, Quantities(html)[id]);
    }

    [Fact]
    public async Task Guest_WithNoCartYet_SeesAnEmptyCartAndGetsNoCookie()
    {
        var response = await _factory.CreateBrowser().GetAsync("/Cart");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Empty(Quantities(WebUtility.HtmlDecode(await response.Content.ReadAsStringAsync())));
        Assert.DoesNotContain(response.SetCookieHeaders(), c => c.StartsWith(CartCookieName + "="));
    }

    [Fact]
    public async Task Guest_WithAMalformedCartCookie_SeesAnEmptyCart()
    {
        var html = await CartPageWithTokenAsync("not a valid token!!");

        Assert.Empty(Quantities(html));
    }

    [Fact]
    public async Task Update_SetsTheQuantity_AndZeroRemovesTheLine()
    {
        var id = await SeedProductAsync("Update Pen", 2m, stock: 20);
        var browser = _factory.CreateBrowser();
        await AddAsync(browser, id);

        var updated = await SetQuantityAsync(browser, id, 5);
        Assert.Equal(HttpStatusCode.Redirect, updated.StatusCode);
        Assert.Equal(5, Quantities(await CartPageAsync(browser))[id]);

        await SetQuantityAsync(browser, id, 0);
        Assert.Empty(Quantities(await CartPageAsync(browser)));
    }

    [Fact]
    public async Task Remove_DeletesOnlyThatLine()
    {
        var keep = await SeedProductAsync("Keeper", 2m, stock: 20);
        var drop = await SeedProductAsync("Dropper", 2m, stock: 20);
        var browser = _factory.CreateBrowser();
        await AddAsync(browser, keep);
        await AddAsync(browser, drop);

        var removed = await RemoveAsync(browser, drop);

        Assert.Equal(HttpStatusCode.Redirect, removed.StatusCode);
        var lines = Quantities(await CartPageAsync(browser));
        Assert.Equal([keep], lines.Keys);
    }

    [Fact]
    public async Task CartForms_RejectPostsWithoutAnAntiforgeryToken()
    {
        var id = await SeedProductAsync("Forged Pen", 2m, stock: 20);
        var browser = _factory.CreateBrowser();

        var response = await browser.PostAsync("/Cart?handler=Add",
            new FormUrlEncodedContent([KeyValuePair.Create("productId", id.ToString())]));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }
}

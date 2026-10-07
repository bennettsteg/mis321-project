using System.Net;
using System.Text.RegularExpressions;
using CraftStore.Web.Models;

namespace CraftStore.Tests;

/// <summary>
/// Cart behavior through the real Razor pages: plain POST forms (antiforgery, post/redirect/get) and the
/// HttpOnly token cookie that identifies a Guest. Each test arranges its own products so tests never share stock.
/// </summary>
public class CartTests : CartTestBase
{
    public CartTests(CraftStoreWebApplicationFactory factory) : base(factory)
    {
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

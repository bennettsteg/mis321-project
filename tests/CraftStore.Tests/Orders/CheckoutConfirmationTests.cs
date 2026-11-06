using System.Net;
using System.Text.RegularExpressions;

namespace CraftStore.Tests;

/// <summary>
/// The whole flow end to end through the real host, as a Guest and as a Customer: add to Cart, check out, land on
/// the confirmation page. Also what that page shows (and must not show) and how it handles a bad code.
/// </summary>
public class CheckoutConfirmationTests : CartTestBase
{
    public CheckoutConfirmationTests(CraftStoreWebApplicationFactory factory) : base(factory)
    {
    }

    /// <summary>Checks out with the standard valid form and follows the redirect, as a browser would.</summary>
    private static async Task<(string Code, HttpResponseMessage Page)> CheckOutAsync(HttpClient browser)
    {
        var placed = await browser.SubmitFormAsync("/Checkout", CheckoutPageTests.ValidFields());
        Assert.Equal(HttpStatusCode.Redirect, placed.StatusCode);
        var location = placed.Headers.Location!.OriginalString;
        var page = await browser.GetAsync(location);
        return (location[(location.LastIndexOf('/') + 1)..], page);
    }

    private static async Task<string> HtmlAsync(HttpResponseMessage response) =>
        WebUtility.HtmlDecode(await response.Content.ReadAsStringAsync());

    [Fact]
    public async Task Guest_FullFlow_EndsOnAConfirmationWithTheCodeItemsAndAllFourAmounts()
    {
        var paint = await SeedProductAsync("Gouache Set", 12.99m, stock: 5);
        var brush = await SeedProductAsync("Flat Brush", 4.50m, stock: 5);
        var browser = _factory.CreateBrowser();
        await AddAsync(browser, paint);
        await AddAsync(browser, paint);
        await AddAsync(browser, brush);

        var (code, page) = await CheckOutAsync(browser);

        Assert.Equal(HttpStatusCode.OK, page.StatusCode);
        var html = await HtmlAsync(page);
        Assert.Matches(new Regex($"data-confirmation-code>{code}<"), html);
        Assert.Contains("Gouache Set", html);
        Assert.Contains("× 2 at $12.99", html);
        Assert.Contains("Flat Brush", html);
        Assert.Contains("data-total=\"subtotal\">$30.48<", html);
        Assert.Contains("data-total=\"shipping\">$5.99<", html);
        Assert.Contains("data-total=\"tax\">$2.44<", html);
        Assert.Contains("data-total=\"total\">$38.91<", html);
        Assert.Contains("Shipping to Ada Lovelace, Tuscaloosa.", html);
        Assert.Contains("demo card ending 4242", html);
        Assert.Contains("top-bar__cart-count\">0<", html);
    }

    [Fact]
    public async Task Customer_FullFlow_EndsOnTheConfirmation_WithAnEmptyCart()
    {
        await _factory.SeedCustomerAsync("flow@example.test", "Password123!");
        var id = await SeedProductAsync("Yarn Bowl", 21.00m, stock: 3);
        var browser = _factory.CreateBrowser();
        await browser.LoginCustomerAsync("flow@example.test", "Password123!");
        await AddAsync(browser, id);

        var (code, page) = await CheckOutAsync(browser);

        Assert.Equal(HttpStatusCode.OK, page.StatusCode);
        Assert.Contains(code, await HtmlAsync(page));
        Assert.Contains("Your cart is empty.", await CartPageAsync(browser));
    }

    [Fact]
    public async Task Confirmation_ShowsOnlyTheShipToNameAndCity_NeverTheFullAddressEmailOrCard()
    {
        var id = await SeedProductAsync("Knitting Needles", 8.00m, stock: 5);
        var browser = _factory.CreateBrowser();
        await AddAsync(browser, id);

        var html = await HtmlAsync((await CheckOutAsync(browser)).Page);

        Assert.DoesNotContain("1 Main St", html);
        Assert.DoesNotContain("35401", html);
        Assert.DoesNotContain("ada@example.test", html);
        Assert.DoesNotContain("4242 4242", html);
    }

    [Fact]
    public async Task Confirmation_KeepsTheSavedAmounts_WhenThePriceChangesLater()
    {
        var id = await SeedProductAsync("Stitch Markers", 10.00m, stock: 5);
        var browser = _factory.CreateBrowser();
        await AddAsync(browser, id);
        var (code, _) = await CheckOutAsync(browser);

        await ChangeProductAsync(id, p => { p.Price = 50.00m; p.Name = "Renamed Markers"; });
        var html = await HtmlAsync(await _factory.CreateBrowser().GetAsync($"/Checkout/Confirmation/{code}"));

        Assert.Contains("Stitch Markers", html);
        Assert.Contains("data-total=\"total\">$16.79<", html);   // 10.00 + 5.99 + 0.80, as placed
    }

    [Fact]
    public async Task Confirmation_OpensWithTheCodeTypedInLowerCase()
    {
        var id = await SeedProductAsync("Crochet Hook", 3.00m, stock: 5);
        var browser = _factory.CreateBrowser();
        await AddAsync(browser, id);
        var (code, _) = await CheckOutAsync(browser);

        var response = await _factory.CreateBrowser().GetAsync($"/Checkout/Confirmation/{code.ToLowerInvariant()}");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task Confirmation_IsNeverCached()
    {
        var id = await SeedProductAsync("Row Counter", 2.00m, stock: 5);
        var browser = _factory.CreateBrowser();
        await AddAsync(browser, id);

        var (_, page) = await CheckOutAsync(browser);

        Assert.True(page.Headers.CacheControl?.NoStore);
    }

    [Theory]
    [InlineData("CS-AAAAAAAA")]
    [InlineData("not-a-code")]
    public async Task UnknownCode_ShowsAFriendlyNotFoundPage(string code)
    {
        var response = await _factory.CreateBrowser().GetAsync($"/Checkout/Confirmation/{code}");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Contains("We couldn't find an order with that confirmation code.", await HtmlAsync(response));
    }
}

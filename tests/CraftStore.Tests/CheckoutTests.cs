using System.Net;
using System.Text.RegularExpressions;
using CraftStore.Web.Models;
using CraftStore.Web.Services.Orders;
using Microsoft.EntityFrameworkCore;

namespace CraftStore.Tests;

/// <summary>
/// Demo Checkout through the real Razor pages: a Cart becomes an Online Order, stock drops, the Cart empties and the
/// Order Confirmation Code is shown on the confirmation page. No payment is processed.
/// </summary>
public class CheckoutTests : CartTestBase
{
    private static readonly Regex CodeOnPage = new(@"data-confirmation-code=""([^""]+)""");

    public CheckoutTests(CraftStoreWebApplicationFactory factory) : base(factory)
    {
    }

    private static Dictionary<string, string> GuestContact(string name = "Gwen Guest", string email = "gwen@example.com") => new()
    {
        ["Input.Name"] = name,
        ["Input.Email"] = email
    };

    private static Task<HttpResponseMessage> CheckoutAsync(HttpClient client, Dictionary<string, string>? fields = null) =>
        client.SubmitFormAsync("/Checkout", fields ?? []);

    private static async Task<string> ConfirmedCodeAsync(HttpClient client, HttpResponseMessage checkout)
    {
        Assert.Equal(HttpStatusCode.Redirect, checkout.StatusCode);
        var page = await client.GetAsync(checkout.Headers.Location);
        Assert.Equal(HttpStatusCode.OK, page.StatusCode);
        var match = CodeOnPage.Match(await page.Content.ReadAsStringAsync());
        Assert.True(match.Success, "The confirmation page should show the Order Confirmation Code.");
        return match.Groups[1].Value;
    }

    private async Task<Order> OrderAsync(string code)
    {
        Order? order = null;
        await _factory.SeedAsync(async db =>
            order = await db.Orders.Include(o => o.Lines).SingleAsync(o => o.ConfirmationCode == code));
        return order!;
    }

    private async Task<int> StockOfAsync(int productId)
    {
        var stock = 0;
        await _factory.SeedAsync(async db => stock = (await db.Products.FindAsync(productId))!.StockQuantity);
        return stock;
    }

    [Fact]
    public async Task Guest_Checkout_CreatesAnOnlineOrderAndShowsTheConfirmationCode()
    {
        var pen = await SeedProductAsync("Checkout Pen", 2.50m, stock: 10);
        var glue = await SeedProductAsync("Checkout Glue", 4m, stock: 10);
        var browser = _factory.CreateBrowser();
        await AddAsync(browser, pen);
        await AddAsync(browser, pen);
        await AddAsync(browser, glue);

        var code = await ConfirmedCodeAsync(browser, await CheckoutAsync(browser, GuestContact()));

        var order = await OrderAsync(code);
        Assert.Equal(OrderChannel.Online, order.Channel);
        Assert.Equal(OrderStatus.Placed, order.Status);
        Assert.Equal("Gwen Guest", order.ContactName);
        Assert.Equal("gwen@example.com", order.ContactEmail);
        Assert.Null(order.CustomerId);
        Assert.Equal(9m, order.Total);
        Assert.InRange((DateTime.UtcNow - order.PlacedUtc).TotalMinutes, -1, 1);
        Assert.Equal(2, order.Lines.Count);
        var penLine = order.Lines.Single(l => l.ProductId == pen);
        Assert.Equal((2, 2.50m), (penLine.Quantity, penLine.UnitPrice));
    }

    [Fact]
    public async Task Checkout_RecordsTheUnitPriceAtPurchase_SoLaterPriceEditsDoNotRewriteTheOrder()
    {
        var id = await SeedProductAsync("Repriced Pen", 5m, stock: 10);
        var browser = _factory.CreateBrowser();
        await AddAsync(browser, id);
        var code = await ConfirmedCodeAsync(browser, await CheckoutAsync(browser, GuestContact()));

        await ChangeProductAsync(id, p => p.Price = 99m);

        var order = await OrderAsync(code);
        Assert.Equal(5m, order.Lines.Single().UnitPrice);
        Assert.Equal(5m, order.Total);
    }

    [Fact]
    public async Task Customer_Checkout_UsesTheirAccountNameAndEmail()
    {
        var email = $"customer-{Guid.NewGuid():N}@example.com";
        await _factory.SeedCustomerAsync(email, "correct-horse-battery");
        var id = await SeedProductAsync("Customer Pen", 3m, stock: 10);
        var browser = _factory.CreateBrowser();
        await browser.LoginCustomerAsync(email, "correct-horse-battery");
        await AddAsync(browser, id);

        var code = await ConfirmedCodeAsync(browser, await CheckoutAsync(browser));

        var order = await OrderAsync(code);
        Assert.Equal("Test Customer", order.ContactName);
        Assert.Equal(email, order.ContactEmail);
        Assert.NotNull(order.CustomerId);
        Assert.Equal(OrderChannel.Online, order.Channel);
    }

    [Fact]
    public async Task Checkout_DecreasesStockAndEmptiesTheCart()
    {
        var id = await SeedProductAsync("Stock Pen", 1m, stock: 5);
        var browser = _factory.CreateBrowser();
        await AddAsync(browser, id);
        await SetQuantityAsync(browser, id, 3);

        await ConfirmedCodeAsync(browser, await CheckoutAsync(browser, GuestContact()));

        Assert.Equal(2, await StockOfAsync(id));
        Assert.Empty(Quantities(await CartPageAsync(browser)));
    }

    [Fact]
    public async Task Checkout_WithMoreThanTheStockInHand_IsRefusedWithoutCreatingAnOrder()
    {
        var id = await SeedProductAsync("Scarce Pen", 1m, stock: 5);
        var browser = _factory.CreateBrowser();
        await AddAsync(browser, id);
        await SetQuantityAsync(browser, id, 4);
        await ChangeProductAsync(id, p => p.StockQuantity = 2); // someone else bought most of it meanwhile
        var email = $"refused-{Guid.NewGuid():N}@example.com";

        var response = await CheckoutAsync(browser, GuestContact(email: email));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("Scarce Pen", WebUtility.HtmlDecode(await response.Content.ReadAsStringAsync()));
        Assert.Equal(2, await StockOfAsync(id));
        await _factory.SeedAsync(async db => Assert.Equal(4, (await db.CartItems.SingleAsync(i => i.ProductId == id)).Quantity));
        await _factory.SeedAsync(async db => Assert.False(await db.Orders.AnyAsync(o => o.ContactEmail == email)));
    }

    [Fact]
    public async Task Checkout_RefusesAnOutOfStockLineAndKeepsEveryOtherLineUntouched()
    {
        var gone = await SeedProductAsync("Sold Out Pen", 1m, stock: 1);
        var fine = await SeedProductAsync("Plenty Pen", 1m, stock: 9);
        var browser = _factory.CreateBrowser();
        await AddAsync(browser, gone);
        await AddAsync(browser, fine);
        await ChangeProductAsync(gone, p => p.StockQuantity = 0);

        var response = await CheckoutAsync(browser, GuestContact());

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(9, await StockOfAsync(fine));
    }

    [Fact]
    public async Task Checkout_WithAnEmptyCart_SendsTheVisitorToTheCart()
    {
        var browser = _factory.CreateBrowser();

        var page = await browser.GetAsync("/Checkout");
        var post = await browser.SubmitFormAsync("/Account/Login", GuestContact(), "/Checkout");

        Assert.Equal(HttpStatusCode.Redirect, page.StatusCode);
        Assert.Equal("/Cart", page.Headers.Location?.OriginalString);
        Assert.Equal("/Cart", post.Headers.Location?.OriginalString);
    }

    [Theory]
    [InlineData("", "gwen@example.com", "Enter your name.")]
    [InlineData("Gwen", "", "Enter your email.")]
    [InlineData("Gwen", "not-an-email", "Enter a valid email address.")]
    public async Task Guest_Checkout_WithoutValidContactDetails_ShowsTheProblemAndCreatesNoOrder(string name, string email, string message)
    {
        var id = await SeedProductAsync("Contact Pen", 1m, stock: 5);
        var browser = _factory.CreateBrowser();
        await AddAsync(browser, id);

        var response = await CheckoutAsync(browser, GuestContact(name, email));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains(message, WebUtility.HtmlDecode(await response.Content.ReadAsStringAsync()));
        Assert.Equal(5, await StockOfAsync(id));
    }

    [Fact]
    public async Task ConfirmationCodes_AreUniqueAcrossOrders_AndUseOnlyTheUnambiguousUpperCaseAlphabet()
    {
        var id = await SeedProductAsync("Many Orders Pen", 1m, stock: 50);
        var codes = new List<string>();
        for (var i = 0; i < 8; i++)
        {
            var browser = _factory.CreateBrowser();
            await AddAsync(browser, id);
            codes.Add(await ConfirmedCodeAsync(browser, await CheckoutAsync(browser, GuestContact())));
        }

        Assert.Equal(codes.Count, codes.Distinct().Count());
        Assert.All(codes, code => Assert.Matches("^[ABCDEFGHJKLMNPQRSTUVWXYZ23456789]{8,10}$", code));
    }

    [Fact]
    public void Generator_UsesAnAlphabetWithoutLookAlikes_AndAnAllowedLength()
    {
        var codes = Enumerable.Range(0, 2000).Select(_ => OrderConfirmationCode.Generate()).ToList();

        Assert.All(codes, code => Assert.Matches("^[A-HJ-NP-Z2-9]{8,10}$", code));
        Assert.True(codes.Distinct().Count() > 1990, "Codes should be random, not a sequence.");
    }
}

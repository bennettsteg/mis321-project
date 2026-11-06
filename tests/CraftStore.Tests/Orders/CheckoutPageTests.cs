using System.Net;
using CraftStore.Web.Data;
using CraftStore.Web.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace CraftStore.Tests;

/// <summary>
/// The Checkout page through the real host: a plain POST form with antiforgery, field errors shown inline, the
/// Customer's email prefilled, and a successful Order that clears the Cart and redirects to its confirmation.
/// </summary>
public class CheckoutPageTests : CartTestBase
{
    public CheckoutPageTests(CraftStoreWebApplicationFactory factory) : base(factory)
    {
    }

    internal static Dictionary<string, string> ValidFields() => new()
    {
        ["Input.Email"] = "ada@example.test",
        ["Input.FullName"] = "Ada Lovelace",
        ["Input.AddressLine1"] = "1 Main St",
        ["Input.City"] = "Tuscaloosa",
        ["Input.State"] = "AL",
        ["Input.PostalCode"] = "35401",
        ["Input.CardName"] = "Ada Lovelace",
        ["Input.CardNumber"] = "4242 4242 4242 4242",
        ["Input.CardExpiry"] = "12/30",
        ["Input.CardCvc"] = "123"
    };

    private static Task<HttpResponseMessage> PlaceOrderAsync(HttpClient browser, Dictionary<string, string> fields) =>
        browser.SubmitFormAsync("/Checkout", fields);

    private static async Task<string> HtmlAsync(HttpResponseMessage response) =>
        WebUtility.HtmlDecode(await response.Content.ReadAsStringAsync());

    private async Task<T> QueryAsync<T>(Func<CraftStoreDbContext, Task<T>> query)
    {
        using var scope = _factory.Services.CreateScope();
        return await query(scope.ServiceProvider.GetRequiredService<CraftStoreDbContext>());
    }

    private Task<Order?> OrderAsync(string code) =>
        QueryAsync(db => db.Orders.Include(o => o.Items).SingleOrDefaultAsync(o => o.ConfirmationCode == code));

    private static string CodeFrom(HttpResponseMessage response)
    {
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        var location = response.Headers.Location!.OriginalString;
        Assert.StartsWith("/Checkout/Confirmation/CS-", location);
        return location["/Checkout/Confirmation/".Length..];
    }

    // ---- Showing the page ----

    [Fact]
    public async Task EmptyCart_RedirectsToTheCart()
    {
        var response = await _factory.CreateBrowser().GetAsync("/Checkout");

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Equal("/Cart", response.Headers.Location!.OriginalString);
    }

    [Fact]
    public async Task CartWithASoldOutItem_RedirectsToTheCartWithAnExplanation()
    {
        var id = await SeedProductAsync("Sequins", 2.00m, stock: 2);
        var browser = _factory.CreateBrowser();
        await AddAsync(browser, id);
        await ChangeProductAsync(id, p => p.StockQuantity = 0);

        var response = await browser.GetAsync("/Checkout");

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Contains("Some items in your cart changed in stock.", await CartPageAsync(browser));
    }

    [Fact]
    public async Task Page_ShowsTheFormItemsAndAllFourTotals()
    {
        var id = await SeedProductAsync("Embroidery Hoop", 12.99m, stock: 5);
        var browser = _factory.CreateBrowser();
        await AddAsync(browser, id);

        var response = await browser.GetAsync("/Checkout");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var html = await HtmlAsync(response);
        Assert.Contains("Embroidery Hoop", html);
        Assert.Contains("data-total=\"subtotal\">$12.99<", html);
        Assert.Contains("data-total=\"shipping\">$5.99<", html);
        Assert.Contains("data-total=\"tax\">$1.04<", html);
        Assert.Contains("data-total=\"total\">$20.02<", html);
        Assert.Contains("Tax (8%)", html);
        Assert.Contains("name=\"Input.PostalCode\"", html);
        Assert.Contains("name=\"__RequestVerificationToken\"", html);
        Assert.Contains("no real payment is processed", html);
    }

    [Fact]
    public async Task Customer_SeesTheirEmailFilledIn()
    {
        await _factory.SeedCustomerAsync("prefill@example.test", "Password123!");
        var id = await SeedProductAsync("Quilting Pins", 3.00m, stock: 5);
        var browser = _factory.CreateBrowser();
        await browser.LoginCustomerAsync("prefill@example.test", "Password123!");
        await AddAsync(browser, id);

        var html = await HtmlAsync(await browser.GetAsync("/Checkout"));

        Assert.Matches("name=\"Input.Email\" value=\"prefill@example.test\"", html);
    }

    [Fact]
    public async Task Guest_StartsWithAnEmptyEmail()
    {
        var id = await SeedProductAsync("Thimble", 1.00m, stock: 5);
        var browser = _factory.CreateBrowser();
        await AddAsync(browser, id);

        var html = await HtmlAsync(await browser.GetAsync("/Checkout"));

        Assert.Contains("name=\"Input.Email\" value=\"\"", html);
    }

    [Fact]
    public async Task PaymentFields_AreWiredToTheAutoFormatter()
    {
        var id = await SeedProductAsync("Embroidery Hoop", 4.00m, stock: 5);
        var browser = _factory.CreateBrowser();
        await AddAsync(browser, id);

        var html = await HtmlAsync(await browser.GetAsync("/Checkout"));

        Assert.Contains("/js/checkout-format.js", html);
        Assert.Contains("data-format=\"card-number\"", html);
        Assert.Contains("data-format=\"card-expiry\"", html);
    }

    // ---- Submitting ----

    [Fact]
    public async Task PostWithoutAnAntiforgeryToken_IsRejected()
    {
        var id = await SeedProductAsync("Bobbins", 2.00m, stock: 5);
        var browser = _factory.CreateBrowser();
        await AddAsync(browser, id);

        var response = await browser.PostAsync("/Checkout", new FormUrlEncodedContent(ValidFields()));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(1, Quantities(await CartPageAsync(browser))[id]);
    }

    [Fact]
    public async Task InvalidFields_ShowTheMessagesInline_AndPlaceNothing()
    {
        var id = await SeedProductAsync("Seam Ripper", 4.00m, stock: 5);
        var browser = _factory.CreateBrowser();
        await AddAsync(browser, id);
        var fields = ValidFields();
        fields["Input.Email"] = "";
        fields["Input.PostalCode"] = "123";
        fields["Input.CardNumber"] = "4242 4242 4242 4241";

        var response = await PlaceOrderAsync(browser, fields);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var html = await HtmlAsync(response);
        Assert.Contains("Enter your email.", html);
        Assert.Contains("Enter a 5-digit ZIP code, e.g. 35401.", html);
        Assert.Contains("Ada Lovelace", html);                   // what was typed is kept...
        Assert.DoesNotContain("4242 4242 4242 4241", html);      // ...except the card number
        Assert.Equal(5, await QueryAsync(db => db.Products.Where(p => p.Id == id).Select(p => p.StockQuantity).SingleAsync()));
        Assert.Equal(1, Quantities(await CartPageAsync(browser))[id]);
    }

    [Fact]
    public async Task BadCardNumber_IsReportedNextToTheField()
    {
        var id = await SeedProductAsync("Tailor's Chalk", 2.50m, stock: 5);
        var browser = _factory.CreateBrowser();
        await AddAsync(browser, id);
        var fields = ValidFields();
        fields["Input.CardNumber"] = "1234 5678 9012 3456";

        var html = await HtmlAsync(await PlaceOrderAsync(browser, fields));

        Assert.Contains("Enter a valid card number. For this demo, use 4242 4242 4242 4242.", html);
    }

    [Fact]
    public async Task Guest_PlacesAnOrder_RedirectsToItsConfirmation_AndTheCartIsCleared()
    {
        var id = await SeedProductAsync("Fabric Scissors", 18.00m, stock: 4);
        var browser = _factory.CreateBrowser();
        await AddAsync(browser, id);
        await SetQuantityAsync(browser, id, 2);

        var response = await PlaceOrderAsync(browser, ValidFields());

        var order = await OrderAsync(CodeFrom(response));
        Assert.NotNull(order);
        Assert.Null(order.CustomerId);
        Assert.Equal(OrderChannel.Online, order.Channel);
        Assert.Equal((36.00m, 5.99m, 2.88m, 44.87m), (order.Subtotal, order.ShippingFee, order.Tax, order.Total));
        Assert.Equal(2, Assert.Single(order.Items).Quantity);
        Assert.Equal(2, await QueryAsync(db => db.Products.Where(p => p.Id == id).Select(p => p.StockQuantity).SingleAsync()));
        Assert.Contains(response.SetCookieHeaders(), c => c.StartsWith(CartCookieName + "=;"));   // cookie retired

        var cart = await CartPageAsync(browser);
        Assert.Contains("Your cart is empty.", cart);
        Assert.Contains("top-bar__cart-count\">0<", cart);
    }

    [Fact]
    public async Task Customer_PlacesAnOrder_LinkedToTheirAccount()
    {
        await _factory.SeedCustomerAsync("buyer@example.test", "Password123!");
        var id = await SeedProductAsync("Measuring Tape", 3.25m, stock: 5);
        var browser = _factory.CreateBrowser();
        await browser.LoginCustomerAsync("buyer@example.test", "Password123!");
        await AddAsync(browser, id);

        var order = await OrderAsync(CodeFrom(await PlaceOrderAsync(browser, ValidFields())));

        var customerId = await QueryAsync(db => db.Customers.Where(c => c.Email == "buyer@example.test").Select(c => c.Id).SingleAsync());
        Assert.Equal(customerId, order!.CustomerId);
        Assert.Contains("Your cart is empty.", await CartPageAsync(browser));
    }

    [Fact]
    public async Task PriceChangedAfterThePageWasShown_ShowsTheNewTotal_AndPlacesNothing()
    {
        var id = await SeedProductAsync("Rotary Cutter", 10.00m, stock: 5);
        var browser = _factory.CreateBrowser();
        await AddAsync(browser, id);
        var token = await browser.GetAntiforgeryTokenAsync("/Checkout");   // the page as shown: total $16.79
        await ChangeProductAsync(id, p => p.Price = 20.00m);

        var fields = ValidFields();
        fields["ExpectedTotal"] = "16.79";
        fields["__RequestVerificationToken"] = token;
        var response = await browser.PostAsync("/Checkout", new FormUrlEncodedContent(fields));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var html = await HtmlAsync(response);
        Assert.Contains("Prices changed since you started Checkout.", html);
        Assert.Contains("data-total=\"total\">$27.59<", html);      // 20.00 + 5.99 + 1.60
        Assert.Contains("name=\"ExpectedTotal\" value=\"27.59\"", html);
        Assert.Equal(5, await QueryAsync(db => db.Products.Where(p => p.Id == id).Select(p => p.StockQuantity).SingleAsync()));
    }

    [Fact]
    public async Task StockSoldOutAfterThePageWasShown_SendsTheShopperBackToTheCart()
    {
        var id = await SeedProductAsync("Cutting Mat", 15.00m, stock: 1);
        var browser = _factory.CreateBrowser();
        await AddAsync(browser, id);
        var token = await browser.GetAntiforgeryTokenAsync("/Checkout");
        await ChangeProductAsync(id, p => p.StockQuantity = 0);

        var fields = ValidFields();
        fields["__RequestVerificationToken"] = token;
        var response = await browser.PostAsync("/Checkout", new FormUrlEncodedContent(fields));

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Equal("/Cart", response.Headers.Location!.OriginalString);
        Assert.Contains("Some items in your cart changed in stock.", await CartPageAsync(browser));
    }

    [Fact]
    public async Task SubmittingTwice_PlacesOnlyOneOrder()
    {
        var id = await SeedProductAsync("Pinking Shears", 22.00m, stock: 5);
        var browser = _factory.CreateBrowser();
        await AddAsync(browser, id);
        var token = await browser.GetAntiforgeryTokenAsync("/Checkout");
        var fields = ValidFields();
        fields["__RequestVerificationToken"] = token;

        var first = await browser.PostAsync("/Checkout", new FormUrlEncodedContent(fields));
        var second = await browser.PostAsync("/Checkout", new FormUrlEncodedContent(fields));   // a double-click

        CodeFrom(first);
        Assert.Equal("/Cart", second.Headers.Location!.OriginalString);
        Assert.Equal(4, await QueryAsync(db => db.Products.Where(p => p.Id == id).Select(p => p.StockQuantity).SingleAsync()));
    }
}

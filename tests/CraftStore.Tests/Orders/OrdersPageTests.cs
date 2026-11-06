using System.Net;
using CraftStore.Web.Models;
using Microsoft.EntityFrameworkCore;

namespace CraftStore.Tests;

/// <summary>
/// The Orders &amp; Returns page (/Orders) through the real host: a Customer sees their own Orders and Returns, a
/// Guest is offered log in or a lookup by Order Confirmation Code, and neither ever sees someone else's Order.
/// </summary>
public class OrdersPageTests : IClassFixture<CraftStoreWebApplicationFactory>
{
    private readonly CraftStoreWebApplicationFactory _factory;

    public OrdersPageTests(CraftStoreWebApplicationFactory factory) => _factory = factory;

    private static async Task<string> HtmlAsync(HttpResponseMessage response) =>
        WebUtility.HtmlDecode(await response.Content.ReadAsStringAsync());

    private static Order NewOrder(string code, int? customerId, OrderStatus status = OrderStatus.Placed, string product = "Acrylic Paint Set") => new()
    {
        ConfirmationCode = code,
        Channel = OrderChannel.Online,
        Status = status,
        PlacedAtUtc = new DateTime(2026, 11, 4, 15, 0, 0, DateTimeKind.Utc),
        CustomerId = customerId,
        ContactEmail = "private@example.test",
        ShipName = "Someone",
        ShipAddressLine1 = "1 Secret Street",
        ShipCity = "Tuscaloosa",
        ShipState = "AL",
        ShipPostalCode = "35401",
        PaymentCardLast4 = "4242",
        Subtotal = 25.98m, ShippingFee = 5.99m, Tax = 2.08m, Total = 34.05m,
        Items = [new OrderItem { ProductId = 1, ProductName = product, UnitPrice = 12.99m, Quantity = 2, LineTotal = 25.98m }]
    };

    private async Task<int> SeedCustomerWithOrdersAsync(string email, params Func<int, Order>[] orders)
    {
        await _factory.SeedCustomerAsync(email, "pw-for-orders-page");
        var customerId = 0;
        await _factory.SeedAsync(async db =>
        {
            customerId = (await db.Customers.SingleAsync(c => c.Email == email)).Id;
            db.Orders.AddRange(orders.Select(make => make(customerId)));
        });
        return customerId;
    }

    private async Task<HttpClient> LoggedInAsync(string email)
    {
        var browser = _factory.CreateBrowser();
        await browser.LoginCustomerAsync(email, "pw-for-orders-page");
        return browser;
    }

    // ---- Guest ----

    [Fact]
    public async Task Guest_IsOfferedLogInAndALookupByCode()
    {
        var html = await HtmlAsync(await _factory.CreateBrowser().GetAsync("/Orders"));

        Assert.Contains("Log in to see your orders", html);
        Assert.Contains("href=\"/Account/Login?returnUrl=%2FOrders\"", html);
        Assert.Contains("href=\"/Account/Register?returnUrl=%2FOrders\"", html);
        Assert.Contains("name=\"code\"", html);
        Assert.DoesNotContain("Your orders", html);
    }

    [Fact]
    public async Task Guest_LookupByCode_ShowsThatOrdersStatusAndLines()
    {
        await _factory.SeedAsync(db => { db.Orders.Add(NewOrder("CS-GUESTAA2", null, product: "Guest Gouache")); return Task.CompletedTask; });

        var html = await HtmlAsync(await _factory.CreateBrowser().GetAsync("/Orders?code=cs-guestaa2"));

        Assert.Contains("data-order-code=\"CS-GUESTAA2\"", html);
        Assert.Contains("Order placed", html);
        Assert.Contains("Guest Gouache", html);
        Assert.Contains("$34.05", html);
        Assert.DoesNotContain("couldn't find", html);
    }

    [Fact]
    public async Task Guest_LookupOfAReturnedOrder_ShowsItAsReturned()
    {
        await _factory.SeedAsync(db => { db.Orders.Add(NewOrder("CS-GUESTBB2", null, OrderStatus.Returned)); return Task.CompletedTask; });

        var html = await HtmlAsync(await _factory.CreateBrowser().GetAsync("/Orders?code=CS-GUESTBB2"));

        Assert.Contains("order-card__status--returned", html);
        Assert.Contains(">Returned<", html);
    }

    [Fact]
    public async Task Guest_LookupNeverRevealsTheAddressOrEmail()
    {
        await _factory.SeedAsync(db => { db.Orders.Add(NewOrder("CS-GUESTCC2", null)); return Task.CompletedTask; });

        var html = await HtmlAsync(await _factory.CreateBrowser().GetAsync("/Orders?code=CS-GUESTCC2"));

        Assert.Contains("CS-GUESTCC2", html);
        Assert.DoesNotContain("1 Secret Street", html);
        Assert.DoesNotContain("35401", html);
        Assert.DoesNotContain("private@example.test", html);
    }

    [Theory]
    [InlineData("CS-NSUCHAA2")]
    [InlineData("nonsense")]
    public async Task Guest_LookupWithAnUnknownCode_SaysNothingWasFound(string code)
    {
        var html = await HtmlAsync(await _factory.CreateBrowser().GetAsync($"/Orders?code={code}"));

        Assert.Contains("We couldn't find an order with that code.", html);
        Assert.DoesNotContain("data-order-code", html);
    }

    [Fact]
    public async Task Page_IsNotCached()
    {
        var response = await _factory.CreateBrowser().GetAsync("/Orders");

        Assert.Contains("no-store", response.Headers.CacheControl?.ToString());
    }

    // ---- Customer ----

    [Fact]
    public async Task Customer_SeesOwnOrders_AndNeverAnotherCustomersOrAGuests()
    {
        await _factory.SeedCustomerAsync("other-orders@example.test", "pw-for-orders-page");
        await SeedCustomerWithOrdersAsync("mine-orders@example.test",
            id => NewOrder("CS-MYNEAAA2", id, product: "My Yarn"));
        await _factory.SeedAsync(async db =>
        {
            var other = await db.Customers.SingleAsync(c => c.Email == "other-orders@example.test");
            db.Orders.Add(NewOrder("CS-THEYAAA2", other.Id, product: "Their Ribbon"));
            db.Orders.Add(NewOrder("CS-GUESTDD2", null, product: "Guest Felt"));
        });

        var html = await HtmlAsync(await (await LoggedInAsync("mine-orders@example.test")).GetAsync("/Orders"));

        Assert.Contains("Your orders", html);
        Assert.Contains("CS-MYNEAAA2", html);
        Assert.Contains("My Yarn", html);
        Assert.DoesNotContain("CS-THEYAAA2", html);
        Assert.DoesNotContain("Their Ribbon", html);
        Assert.DoesNotContain("CS-GUESTDD2", html);
        Assert.DoesNotContain("Log in to see your orders", html);
        Assert.DoesNotContain("name=\"code\"", html);
    }

    [Fact]
    public async Task Customer_ReturnedOrder_AppearsUnderReturns()
    {
        await SeedCustomerWithOrdersAsync("returns-orders@example.test",
            id => NewOrder("CS-KEPTAAA2", id, product: "Kept Thread"),
            id => NewOrder("CS-BACKAAA2", id, OrderStatus.Returned, product: "Sent-Back Paint"));

        var html = await HtmlAsync(await (await LoggedInAsync("returns-orders@example.test")).GetAsync("/Orders"));

        var returns = html[html.IndexOf("Your returns", StringComparison.Ordinal)..];
        Assert.Contains("CS-BACKAAA2", returns);
        Assert.Contains("Sent-Back Paint", returns);
        Assert.DoesNotContain("CS-KEPTAAA2", returns);
        Assert.Contains("CS-KEPTAAA2", html);   // still listed under Your orders
    }

    [Fact]
    public async Task Customer_WithNoOrdersOrReturns_SeesFriendlyEmptyStates()
    {
        await _factory.SeedCustomerAsync("empty-orders@example.test", "pw-for-orders-page");

        var html = await HtmlAsync(await (await LoggedInAsync("empty-orders@example.test")).GetAsync("/Orders"));

        Assert.Contains("You haven't placed any orders yet.", html);
        Assert.Contains("You have no returns.", html);
        Assert.Contains("href=\"/Returns\"", html);
    }

    [Fact]
    public async Task Customer_OrderCode_LinksToItsConfirmationPage()
    {
        await SeedCustomerWithOrdersAsync("link-orders@example.test", id => NewOrder("CS-WYNKAAA2", id));

        var html = await HtmlAsync(await (await LoggedInAsync("link-orders@example.test")).GetAsync("/Orders"));

        Assert.Contains("href=\"/Checkout/Confirmation/CS-WYNKAAA2\"", html);
    }
}

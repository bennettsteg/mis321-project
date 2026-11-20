using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using CraftStore.Web.Controllers.Admin;
using CraftStore.Web.Models;
using CraftStore.Web.Services.Admin;
using Microsoft.EntityFrameworkCore;

namespace CraftStore.Tests;

/// <summary>
/// Ticket #29: the Users page's Customer Lookup (exact email) and Order Lookup (Order Confirmation Code), driven
/// through the real endpoints as a signed-in Cashier or Manager. Each test signs in as its own freshly seeded Staff
/// member, because the lookups are rate-limited per Staff member and the factory is shared.
/// </summary>
public class StaffLookupTests : IClassFixture<CraftStoreWebApplicationFactory>
{
    private const string CustomerUrl = "/api/admin/lookup/customer";
    private const string OrderUrl = "/api/admin/lookup/order";
    private const string Password = "Lookup-pw-123!";

    private readonly CraftStoreWebApplicationFactory _factory;

    public StaffLookupTests(CraftStoreWebApplicationFactory factory) => _factory = factory;

    private sealed record StaffClient(HttpClient Http, string Token);

    private async Task<StaffClient> SignInAsync(StaffRole role = StaffRole.Cashier)
    {
        var email = $"lookup-{Guid.NewGuid():N}@craftstore.test";
        await _factory.SeedStaffAsync(email, Password, role);
        var client = _factory.CreateBrowser();
        await client.LoginStaffAsync(email, Password);
        var token = (await client.GetFromJsonAsync<JsonElement>("/api/admin/me")).GetProperty("antiforgeryToken").GetString()!;
        return new StaffClient(client, token);
    }

    private static Task<HttpResponseMessage> PostAsync(StaffClient staff, string url, object body, bool withToken = true)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, url) { Content = JsonContent.Create(body) };
        if (withToken)
            request.Headers.Add(AdminApiController.AntiforgeryHeaderName, staff.Token);
        return staff.Http.SendAsync(request);
    }

    /// <summary>A Customer with one In-Store and one Online Order, plus another Customer's Order that must never show.</summary>
    private async Task<(string Email, string OnlineCode, string InStoreCode)> SeedCustomerWithOrdersAsync(string name)
    {
        var email = $"shopper-{Guid.NewGuid():N}@example.com";
        var onlineCode = NewCode();
        var inStoreCode = NewCode();
        await _factory.SeedCustomerAsync(email, "pw-for-a-customer", name);
        await _factory.SeedAsync(async db =>
        {
            var customerId = await db.Customers.Where(c => c.Email == email).Select(c => c.Id).SingleAsync();
            db.Orders.Add(NewOrder(onlineCode, customerId, OrderChannel.Online, new DateTime(2026, 10, 1, 15, 0, 0, DateTimeKind.Utc)));
            db.Orders.Add(NewOrder(inStoreCode, customerId, OrderChannel.InStore, new DateTime(2026, 11, 2, 15, 0, 0, DateTimeKind.Utc)));
            db.Orders.Add(NewOrder(NewCode(), customerId: null, OrderChannel.Online, DateTime.UtcNow.AddDays(-1)));
        });
        return (email, onlineCode, inStoreCode);
    }

    private async Task<string> SeedGuestOrderAsync()
    {
        var code = NewCode();
        await _factory.SeedAsync(db =>
        {
            db.Orders.Add(NewOrder(code, customerId: null, OrderChannel.Online, DateTime.UtcNow.AddDays(-2), OrderStatus.Returned));
            return Task.CompletedTask;
        });
        return code;
    }

    private static string NewCode() => Web.Services.Orders.OrderConfirmationCode.New();

    private static Order NewOrder(string code, int? customerId, OrderChannel channel, DateTime placedAt, OrderStatus status = OrderStatus.Placed) => new()
    {
        ConfirmationCode = code,
        Channel = channel,
        Status = status,
        PlacedAtUtc = placedAt,
        CustomerId = customerId,
        ContactEmail = "private-contact@example.com",
        ShipName = "Private Shipname",
        ShipAddressLine1 = "123 Secret Street",
        ShipCity = "Tuscaloosa",
        ShipState = "AL",
        ShipPostalCode = "35401",
        PaymentCardLast4 = "4242",
        Subtotal = 20m,
        ShippingFee = 5.99m,
        Tax = 1.60m,
        Total = 27.59m,
        Items = [new OrderItem { ProductId = 1, ProductName = "Lookup Test Paint", UnitPrice = 10m, Quantity = 2, LineTotal = 20m }]
    };

    // ---- Customer Lookup ----

    [Fact]
    public async Task CustomerLookup_ReturnsTheNameAndOnlyThatCustomersOrdersNewestFirst()
    {
        var (email, onlineCode, inStoreCode) = await SeedCustomerWithOrdersAsync("Avery Brooks");
        var staff = await SignInAsync();

        var response = await PostAsync(staff, CustomerUrl, new { email });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("Avery Brooks", body.GetProperty("name").GetString());

        var orders = body.GetProperty("orders").EnumerateArray().ToList();
        Assert.Equal([inStoreCode, onlineCode], orders.Select(o => o.GetProperty("confirmationCode").GetString()));

        var first = orders[0];
        Assert.Equal("InStore", first.GetProperty("channel").GetString());
        Assert.Equal("Placed", first.GetProperty("status").GetString());
        Assert.Equal(27.59m, first.GetProperty("total").GetDecimal());
        Assert.True(first.TryGetProperty("placedAtUtc", out _));
        var line = Assert.Single(first.GetProperty("lines").EnumerateArray());
        Assert.Equal("Lookup Test Paint", line.GetProperty("productName").GetString());
        Assert.Equal(2, line.GetProperty("quantity").GetInt32());
    }

    [Fact]
    public async Task CustomerLookup_ResponseContainsNoEmailAddressPhonePasswordOrCart()
    {
        var (email, _, _) = await SeedCustomerWithOrdersAsync("Jordan Ellis");
        var staff = await SignInAsync();

        var json = await (await PostAsync(staff, CustomerUrl, new { email })).Content.ReadAsStringAsync();

        Assert.DoesNotContain(email, json, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("private-contact@example.com", json);
        Assert.DoesNotContain("Secret Street", json);
        Assert.DoesNotContain("35401", json);
        Assert.DoesNotContain("Private Shipname", json);
        Assert.DoesNotContain("4242", json);
        foreach (var field in new[] { "\"email\"", "password", "hash", "phone", "address", "cart" })
            Assert.DoesNotContain(field, json, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task CustomerLookup_IgnoresLetterCaseAndSurroundingSpaces()
    {
        var (email, _, _) = await SeedCustomerWithOrdersAsync("Riley Hayes");
        var staff = await SignInAsync();

        var response = await PostAsync(staff, CustomerUrl, new { email = $"  {email.ToUpperInvariant()} " });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("Riley Hayes", (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("name").GetString());
    }

    [Fact]
    public async Task CustomerLookup_DoesNotMatchAPartialEmail()
    {
        var (email, _, _) = await SeedCustomerWithOrdersAsync("Morgan Reed");
        var staff = await SignInAsync();

        var partial = await PostAsync(staff, CustomerUrl, new { email = email[..12] });
        var domainOnly = await PostAsync(staff, CustomerUrl, new { email = "example.com" });

        Assert.Equal(HttpStatusCode.NotFound, partial.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, domainOnly.StatusCode);
    }

    [Fact]
    public async Task CustomerLookup_UnknownEmailIsAPlainNotFound()
    {
        var staff = await SignInAsync();

        var response = await PostAsync(staff, CustomerUrl, new { email = "nobody-here@example.com" });

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(AdminLookupController.CustomerNotFound, body.GetProperty("message").GetString());
    }

    [Fact]
    public async Task CustomerLookup_ACustomerWithNoOrdersIsFoundWithAnEmptyList()
    {
        var email = $"no-orders-{Guid.NewGuid():N}@example.com";
        await _factory.SeedCustomerAsync(email, "pw-for-a-customer", "Casey Lane");
        var staff = await SignInAsync(StaffRole.Manager);

        var body = await (await PostAsync(staff, CustomerUrl, new { email })).Content.ReadFromJsonAsync<JsonElement>();

        Assert.Equal("Casey Lane", body.GetProperty("name").GetString());
        Assert.Empty(body.GetProperty("orders").EnumerateArray());
    }

    // ---- Order Lookup ----

    [Fact]
    public async Task OrderLookup_FindsAGuestsOrderByCodeInAnyLetterCase()
    {
        var code = await SeedGuestOrderAsync();
        var staff = await SignInAsync();

        foreach (var typed in new[] { code, code.ToLowerInvariant(), $" {code.ToLowerInvariant()} " })
        {
            var response = await PostAsync(staff, OrderUrl, new { code = typed });

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            var order = await response.Content.ReadFromJsonAsync<JsonElement>();
            Assert.Equal(code, order.GetProperty("confirmationCode").GetString());
            Assert.Equal("Returned", order.GetProperty("status").GetString());
            Assert.Equal("Online", order.GetProperty("channel").GetString());
            Assert.Equal(27.59m, order.GetProperty("total").GetDecimal());
            Assert.Single(order.GetProperty("lines").EnumerateArray());
        }
    }

    [Fact]
    public async Task OrderLookup_ResponseContainsNoContactOrShippingDetails()
    {
        var code = await SeedGuestOrderAsync();
        var staff = await SignInAsync();

        var json = await (await PostAsync(staff, OrderUrl, new { code })).Content.ReadAsStringAsync();

        Assert.DoesNotContain("private-contact@example.com", json);
        Assert.DoesNotContain("Secret Street", json);
        Assert.DoesNotContain("4242", json);
    }

    [Theory]
    [InlineData("CS-ZZZZZZZZ")]   // right shape, no such Order
    [InlineData("not-a-code")]    // wrong shape
    public async Task OrderLookup_WrongCodeIsAPlainNotFound(string code)
    {
        var staff = await SignInAsync();

        var response = await PostAsync(staff, OrderUrl, new { code });

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(AdminLookupController.OrderNotFound, body.GetProperty("message").GetString());
    }

    // ---- Access, antiforgery and rate limiting ----

    [Theory]
    [InlineData(CustomerUrl)]
    [InlineData(OrderUrl)]
    public async Task Lookups_AnonymousGets401(string url)
    {
        var response = await _factory.CreateBrowser().PostAsJsonAsync(url, new { email = "a@example.com", code = "CS-ZZZZZZZZ" });

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Theory]
    [InlineData(StaffRole.Cashier)]
    [InlineData(StaffRole.Manager)]
    public async Task Lookups_AreOpenToBothStaffRoles(StaffRole role)
    {
        var code = await SeedGuestOrderAsync();
        var staff = await SignInAsync(role);

        Assert.Equal(HttpStatusCode.OK, (await PostAsync(staff, OrderUrl, new { code })).StatusCode);
    }

    [Fact]
    public async Task Lookups_ACustomerCookieGetsNothing()
    {
        var email = $"cookie-{Guid.NewGuid():N}@example.com";
        await _factory.SeedCustomerAsync(email, "pw-for-a-customer");
        var client = _factory.CreateBrowser();
        await client.LoginCustomerAsync(email, "pw-for-a-customer");

        var response = await client.PostAsJsonAsync(CustomerUrl, new { email });

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Lookups_RequireTheAntiforgeryHeader()
    {
        var code = await SeedGuestOrderAsync();
        var staff = await SignInAsync();

        var response = await PostAsync(staff, OrderUrl, new { code }, withToken: false);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Lookups_AreRateLimitedPerStaffMemberAcrossBothLookups()
    {
        var staff = await SignInAsync();
        var colleague = await SignInAsync();

        for (var i = 0; i < StaffLookupRateLimit.PermitLimit; i++)
        {
            var url = i % 2 == 0 ? OrderUrl : CustomerUrl;
            var response = await PostAsync(staff, url, new { code = "CS-ZZZZZZZZ", email = $"guess{i}@example.com" });
            Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        }

        Assert.Equal(HttpStatusCode.TooManyRequests,
            (await PostAsync(staff, OrderUrl, new { code = "CS-ZZZZZZZZ" })).StatusCode);
        Assert.Equal(HttpStatusCode.TooManyRequests,
            (await PostAsync(staff, CustomerUrl, new { email = "one-more@example.com" })).StatusCode);

        // The limit is per Staff member: a colleague at the next till is unaffected.
        Assert.Equal(HttpStatusCode.NotFound,
            (await PostAsync(colleague, OrderUrl, new { code = "CS-ZZZZZZZZ" })).StatusCode);
    }
}

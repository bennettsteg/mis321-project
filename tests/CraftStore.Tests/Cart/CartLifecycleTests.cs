using System.Net;
using CraftStore.Web.Models;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;

namespace CraftStore.Tests;

/// <summary>Carts across restarts, expiry, and the Guest-to-Customer hand-over at login and registration.</summary>
public class CartLifecycleTests : CartTestBase
{
    public CartLifecycleTests(CraftStoreWebApplicationFactory factory) : base(factory)
    {
    }

    private sealed class RestartedHostFactory(string databaseName) : CraftStoreWebApplicationFactory(databaseName);

    private static string UniqueEmail() => $"shopper-{Guid.NewGuid():N}@example.com";

    private async Task<(HttpClient Browser, string Email)> LoggedInCustomerAsync()
    {
        var email = UniqueEmail();
        await _factory.SeedCustomerAsync(email, "correct-horse-battery");
        var browser = _factory.CreateBrowser();
        await browser.LoginCustomerAsync(email, "correct-horse-battery");
        return (browser, email);
    }

    private static string? ClearedCartCookie(HttpResponseMessage response) =>
        response.SetCookieHeaders().FirstOrDefault(c => c.StartsWith(CartCookieName + "=;") || c.StartsWith(CartCookieName + "=,"));

    [Fact]
    public async Task Guest_Cart_SurvivesARestartOfTheHost()
    {
        var id = await SeedProductAsync("Restart Survivor Pen", 4m, stock: 20);
        var token = CartToken(await AddAsync(_factory.CreateBrowser(), id));

        using var restarted = new RestartedHostFactory(_factory.DatabaseName);
        var client = restarted.CreateClient(new WebApplicationFactoryClientOptions
        {
            BaseAddress = new Uri("https://localhost"),
            AllowAutoRedirect = false,
            HandleCookies = false
        });
        var request = new HttpRequestMessage(HttpMethod.Get, "/Cart");
        request.Headers.Add("Cookie", $"{CartCookieName}={token}");
        var html = WebUtility.HtmlDecode(await (await client.SendAsync(request)).Content.ReadAsStringAsync());

        Assert.Equal(1, Quantities(html)[id]);
    }

    [Fact]
    public async Task Customer_SeesTheSameCartFromAnotherBrowserAfterLoggingIn()
    {
        var id = await SeedProductAsync("Cross Device Pen", 4m, stock: 20);
        var (laptop, email) = await LoggedInCustomerAsync();
        await AddAsync(laptop, id);
        await SetQuantityAsync(laptop, id, 3);

        var phone = _factory.CreateBrowser();
        await phone.LoginCustomerAsync(email, "correct-horse-battery");

        Assert.Equal(3, Quantities(await CartPageAsync(phone))[id]);
    }

    [Fact]
    public async Task Customer_Cart_PersistsAcrossLogoutAndLogin()
    {
        var id = await SeedProductAsync("Logout Survivor Pen", 4m, stock: 20);
        var (browser, email) = await LoggedInCustomerAsync();
        await AddAsync(browser, id);
        await browser.SubmitFormAsync("/Cart", new Dictionary<string, string>(), "/Account/Logout");

        Assert.Empty(Quantities(await CartPageAsync(browser)));
        await browser.LoginCustomerAsync(email, "correct-horse-battery");

        Assert.Equal(1, Quantities(await CartPageAsync(browser))[id]);
    }

    [Fact]
    public async Task Login_MergesTheGuestCartIntoTheCustomerCart_QuantitiesAddAndCapAtStock()
    {
        var sharedLine = await SeedProductAsync("Merge Shared Paint", 6m, stock: 5);
        var customerOnly = await SeedProductAsync("Merge Customer Only Felt", 2m, stock: 10);
        var guestOnly = await SeedProductAsync("Merge Guest Only Beads", 3m, stock: 10);
        var (laptop, email) = await LoggedInCustomerAsync();
        await AddAsync(laptop, sharedLine);
        await SetQuantityAsync(laptop, sharedLine, 4);
        await AddAsync(laptop, customerOnly);

        var phone = _factory.CreateBrowser();
        await AddAsync(phone, sharedLine);
        await SetQuantityAsync(phone, sharedLine, 3);
        await AddAsync(phone, guestOnly);
        await SetQuantityAsync(phone, guestOnly, 2);

        await phone.LoginCustomerAsync(email, "correct-horse-battery");

        var merged = Quantities(await CartPageAsync(phone));
        Assert.Equal(5, merged[sharedLine]);      // 4 + 3, capped at stock 5
        Assert.Equal(1, merged[customerOnly]);
        Assert.Equal(2, merged[guestOnly]);
        Assert.Equal(merged, Quantities(await CartPageAsync(laptop)));
    }

    [Fact]
    public async Task Login_WithAGuestCartAndNoCustomerCartYet_AdoptsTheGuestCart()
    {
        var id = await SeedProductAsync("Adopted Pen", 4m, stock: 20);
        var email = UniqueEmail();
        await _factory.SeedCustomerAsync(email, "correct-horse-battery");
        var browser = _factory.CreateBrowser();
        await AddAsync(browser, id);
        await SetQuantityAsync(browser, id, 2);

        await browser.LoginCustomerAsync(email, "correct-horse-battery");

        Assert.Equal(2, Quantities(await CartPageAsync(browser))[id]);
    }

    [Fact]
    public async Task Login_ClearsTheGuestCookie_AndTheOldTokenNoLongerOpensACart()
    {
        var id = await SeedProductAsync("Spent Token Pen", 4m, stock: 20);
        var email = UniqueEmail();
        await _factory.SeedCustomerAsync(email, "correct-horse-battery");
        var browser = _factory.CreateBrowser();
        var token = CartToken(await AddAsync(browser, id));

        var login = await browser.LoginCustomerAsync(email, "correct-horse-battery");

        Assert.NotNull(ClearedCartCookie(login));
        Assert.Empty(Quantities(await CartPageWithTokenAsync(token)));
    }

    [Fact]
    public async Task Login_DropsGuestLinesThatAreNowOutOfStock()
    {
        var id = await SeedProductAsync("Vanished Merge Pen", 4m, stock: 20);
        var email = UniqueEmail();
        await _factory.SeedCustomerAsync(email, "correct-horse-battery");
        var browser = _factory.CreateBrowser();
        await AddAsync(browser, id);
        await ChangeProductAsync(id, p => p.StockQuantity = 0);

        await browser.LoginCustomerAsync(email, "correct-horse-battery");

        Assert.Empty(Quantities(await CartPageAsync(browser)));
    }

    [Fact]
    public async Task Register_MergesTheGuestCartIntoTheNewCustomersCart()
    {
        var id = await SeedProductAsync("Registration Pen", 4m, stock: 20);
        var browser = _factory.CreateBrowser();
        var token = CartToken(await AddAsync(browser, id));

        var email = UniqueEmail();
        var register = await browser.SubmitFormAsync("/Account/Register", new Dictionary<string, string>
        {
            ["Input.Name"] = "Lifecycle Shopper",
            ["Input.Email"] = email,
            ["Input.Password"] = "a-long-enough-password",
            ["Input.ConfirmPassword"] = "a-long-enough-password"
        });

        Assert.Equal(HttpStatusCode.Redirect, register.StatusCode);
        Assert.NotNull(ClearedCartCookie(register));
        Assert.Equal(1, Quantities(await CartPageAsync(browser))[id]);
        Assert.Empty(Quantities(await CartPageWithTokenAsync(token)));
    }

    [Fact]
    public async Task Guest_CartIdleForOverThirtyDays_IsGoneWhenItsTokenIsPresented()
    {
        var id = await SeedProductAsync("Expired Cart Pen", 4m, stock: 20);
        var token = CartToken(await AddAsync(_factory.CreateBrowser(), id));
        await BackdateGuestCartAsync(token, TimeSpan.FromDays(31));

        Assert.Empty(Quantities(await CartPageWithTokenAsync(token)));
    }

    [Fact]
    public async Task Guest_CartIdleForUnderThirtyDays_IsStillThere()
    {
        var id = await SeedProductAsync("Almost Expired Pen", 4m, stock: 20);
        var token = CartToken(await AddAsync(_factory.CreateBrowser(), id));
        await BackdateGuestCartAsync(token, TimeSpan.FromDays(29));

        Assert.Equal(1, Quantities(await CartPageWithTokenAsync(token))[id]);
    }

    [Fact]
    public async Task AddingToACart_AlsoPurgesOtherGuestsExpiredCarts_ButNeverACustomersCart()
    {
        var id = await SeedProductAsync("Janitor Pen", 4m, stock: 20);
        var staleToken = CartToken(await AddAsync(_factory.CreateBrowser(), id));
        await BackdateGuestCartAsync(staleToken, TimeSpan.FromDays(45));
        var (customerBrowser, _) = await LoggedInCustomerAsync();
        await AddAsync(customerBrowser, id);
        await _factory.SeedAsync(async db =>
            (await db.Carts.SingleAsync(c => c.CustomerId != null && c.Items.Any(i => i.ProductId == id)))
                .LastActivityUtc = DateTime.UtcNow.AddDays(-90));

        await AddAsync(_factory.CreateBrowser(), id);

        await _factory.SeedAsync(async db =>
        {
            Assert.False(await db.Carts.AnyAsync(c => c.GuestToken == staleToken));
            Assert.True(await db.Carts.AnyAsync(c => c.CustomerId != null && c.Items.Any(i => i.ProductId == id)));
        });
    }

    [Fact]
    public async Task Guest_AddingAfterTheirCartExpired_StartsAFreshCartWithTheSameCookie()
    {
        var oldProduct = await SeedProductAsync("Old Cart Pen", 4m, stock: 20);
        var newProduct = await SeedProductAsync("New Cart Pen", 4m, stock: 20);
        var browser = _factory.CreateBrowser();
        var token = CartToken(await AddAsync(browser, oldProduct));
        await BackdateGuestCartAsync(token, TimeSpan.FromDays(40));

        await AddAsync(browser, newProduct);

        Assert.Equal([newProduct], Quantities(await CartPageAsync(browser)).Keys);
    }

    private Task BackdateGuestCartAsync(string token, TimeSpan idle) =>
        _factory.SeedAsync(async db =>
            (await db.Carts.SingleAsync(c => c.GuestToken == token)).LastActivityUtc = DateTime.UtcNow - idle);
}

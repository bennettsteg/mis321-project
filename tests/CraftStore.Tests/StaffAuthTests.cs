using System.Net;
using System.Net.Http.Json;
using CraftStore.Web.Models;

namespace CraftStore.Tests;

/// <summary>Staff sign in and out through the real Razor pages at /admin/login and /admin/logout.</summary>
public class StaffAuthTests : IClassFixture<CraftStoreWebApplicationFactory>
{
    public const string StaffCookieName = "CraftStore.Staff";

    public const string SeededManagerEmail = "manager@craftstore.test";
    public const string SeededManagerPassword = "Manager123!";
    public const string SeededCashierEmail = "cashier@craftstore.test";
    public const string SeededCashierPassword = "Cashier123!";

    private readonly CraftStoreWebApplicationFactory _factory;

    public StaffAuthTests(CraftStoreWebApplicationFactory factory) => _factory = factory;

    public static string? StaffSetCookie(HttpResponseMessage response) =>
        response.SetCookieHeaders().FirstOrDefault(c => c.StartsWith(StaffCookieName + "="));

    [Fact]
    public async Task LoginPage_IsReachableAnonymously()
    {
        var response = await _factory.CreateBrowser().GetAsync("/admin/login");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task StaffLoginPage_CarriesTheChatWidget()
    {
        var html = await (await _factory.CreateBrowser().GetAsync("/admin/login")).Content.ReadAsStringAsync();

        Assert.Contains("/css/chat-widget.css", html);
        Assert.Contains("/js/chat-widget.js", html);
    }

    [Theory]
    [InlineData(SeededManagerEmail, SeededManagerPassword)]
    [InlineData(SeededCashierEmail, SeededCashierPassword)]
    public async Task SeededStaff_CanSignInAndAreSentToTheStaffPortal(string email, string password)
    {
        var response = await _factory.CreateBrowser().LoginStaffAsync(email, password);

        Assert.Equal("/admin/", response.Headers.Location?.OriginalString);
        Assert.NotNull(StaffSetCookie(response));
    }

    [Fact]
    public async Task StaffSeededByATest_CanSignIn()
    {
        await _factory.SeedStaffAsync("test-cashier@example.com", "pw-for-test-cashier", StaffRole.Cashier);

        var response = await _factory.CreateBrowser().LoginStaffAsync("test-cashier@example.com", "pw-for-test-cashier");

        Assert.NotNull(StaffSetCookie(response));
    }

    [Fact]
    public async Task WrongPassword_ShowsAnErrorAndSignsNobodyIn()
    {
        var response = await _factory.CreateBrowser().SubmitFormAsync("/admin/login", new Dictionary<string, string>
        {
            ["Input.Email"] = SeededManagerEmail,
            ["Input.Password"] = "not-the-password"
        });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("Invalid email or password.", WebUtility.HtmlDecode(await response.Content.ReadAsStringAsync()));
        Assert.Null(StaffSetCookie(response));
    }

    [Fact]
    public async Task CustomerCredentials_DoNotSignIntoTheStaffLogin()
    {
        await _factory.SeedCustomerAsync("shopper-at-staff-door@example.com", "a-customer-password");

        var response = await _factory.CreateBrowser().SubmitFormAsync("/admin/login", new Dictionary<string, string>
        {
            ["Input.Email"] = "shopper-at-staff-door@example.com",
            ["Input.Password"] = "a-customer-password"
        });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Null(StaffSetCookie(response));
    }

    [Fact]
    public async Task StaffCookie_IsHttpOnlySecureStrictAndASessionCookieSeparateFromTheCustomerCookie()
    {
        var response = await _factory.CreateBrowser().LoginStaffAsync(SeededCashierEmail, SeededCashierPassword);

        var cookie = StaffSetCookie(response)!.ToLowerInvariant();
        Assert.Contains("httponly", cookie);
        Assert.Contains("secure", cookie);
        Assert.Contains("samesite=strict", cookie);
        Assert.DoesNotContain("expires=", cookie);
        Assert.DoesNotContain("max-age=", cookie);
        Assert.DoesNotContain(response.SetCookieHeaders(), c => c.StartsWith("CraftStore.Customer="));
    }

    [Fact]
    public async Task Logout_ClearsTheStaffCookie()
    {
        var client = _factory.CreateBrowser();
        await client.LoginStaffAsync(SeededManagerEmail, SeededManagerPassword);

        var response = await client.SubmitFormAsync("/admin/login", new Dictionary<string, string>(), postUrl: "/admin/logout");

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Equal("/admin/login", response.Headers.Location?.OriginalString);
        Assert.Contains("expires=thu, 01 jan 1970", StaffSetCookie(response)!.ToLowerInvariant());
    }

    [Fact]
    public async Task TheOldJsonStaffLoginEndpoint_IsGone()
    {
        var response = await _factory.CreateBrowser().PostAsJsonAsync("/api/auth/staff/login",
            new { email = SeededManagerEmail, password = SeededManagerPassword });

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }
}

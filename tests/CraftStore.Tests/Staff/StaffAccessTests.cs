using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace CraftStore.Tests;

/// <summary>Staff API access: scheme isolation from the Customer cookie, Role policies, API status codes and CSRF.</summary>
public class StaffAccessTests : IClassFixture<CraftStoreWebApplicationFactory>
{
    private readonly CraftStoreWebApplicationFactory _factory;

    public StaffAccessTests(CraftStoreWebApplicationFactory factory) => _factory = factory;

    private async Task<HttpClient> CashierAsync()
    {
        var client = _factory.CreateBrowser();
        await client.LoginStaffAsync(StaffAuthTests.SeededCashierEmail, StaffAuthTests.SeededCashierPassword);
        return client;
    }

    private async Task<HttpClient> ManagerAsync()
    {
        var client = _factory.CreateBrowser();
        await client.LoginStaffAsync(StaffAuthTests.SeededManagerEmail, StaffAuthTests.SeededManagerPassword);
        return client;
    }

    private async Task<HttpClient> CustomerAsync(string email)
    {
        await _factory.SeedCustomerAsync(email, "pw-for-a-customer");
        var client = _factory.CreateBrowser();
        await client.LoginCustomerAsync(email, "pw-for-a-customer");
        return client;
    }

    [Fact]
    public async Task Anonymous_GetsA401FromTheStaffApiAndIsNotRedirected()
    {
        var response = await _factory.CreateBrowser().GetAsync("/api/admin/me");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Null(response.Headers.Location);
    }

    [Fact]
    public async Task Me_ReturnsTheSignedInCashiersEmailRoleAndAnAntiforgeryToken()
    {
        var response = await (await CashierAsync()).GetAsync("/api/admin/me");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var me = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(StaffAuthTests.SeededCashierEmail, me.GetProperty("email").GetString());
        Assert.Equal("Cashier", me.GetProperty("role").GetString());
        Assert.False(string.IsNullOrWhiteSpace(me.GetProperty("antiforgeryToken").GetString()));
    }

    [Fact]
    public async Task Me_ReportsTheManagerRole()
    {
        var me = await (await ManagerAsync()).GetFromJsonAsync<JsonElement>("/api/admin/me");

        Assert.Equal("Manager", me.GetProperty("role").GetString());
    }

    [Fact]
    public async Task Me_AfterLogout_IsUnauthorized()
    {
        var client = await ManagerAsync();
        await client.SubmitFormAsync("/admin/login", new Dictionary<string, string>(), postUrl: "/admin/logout");

        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/admin/me")).StatusCode);
    }

    [Fact]
    public async Task CustomerCookie_IsRejectedByTheStaffPolicies()
    {
        var customer = await CustomerAsync("customer-at-the-staff-api@example.com");

        Assert.Equal(HttpStatusCode.Unauthorized, (await customer.GetAsync("/api/admin/me")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await customer.GetAsync("/api/admin/test-support/staff")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await customer.GetAsync("/api/admin/test-support/manager")).StatusCode);
    }

    [Fact]
    public async Task StaffCookie_IsNotAcceptedAsACustomerLogin()
    {
        var manager = await ManagerAsync();

        // The default-scheme protected endpoint belongs to the Customer scheme.
        Assert.Equal(HttpStatusCode.Unauthorized, (await manager.GetAsync("/api/test-support/protected")).StatusCode);
    }

    [Fact]
    public async Task Cashier_PassesStaffOnlyButIsForbiddenFromManagerOnly()
    {
        var cashier = await CashierAsync();

        Assert.Equal(HttpStatusCode.OK, (await cashier.GetAsync("/api/admin/test-support/staff")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await cashier.GetAsync("/api/admin/test-support/manager")).StatusCode);
    }

    [Fact]
    public async Task Manager_PassesBothStaffOnlyAndManagerOnly()
    {
        var manager = await ManagerAsync();

        Assert.Equal(HttpStatusCode.OK, (await manager.GetAsync("/api/admin/test-support/staff")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await manager.GetAsync("/api/admin/test-support/manager")).StatusCode);
    }

    [Fact]
    public async Task AnonymousAndCustomerBrowsers_AreRedirectedToTheStaffLoginFromAStaffPage()
    {
        var anonymous = await _factory.CreateBrowser().GetAsync("/test-support/staff-page");
        var customer = await (await CustomerAsync("customer-at-the-staff-page@example.com")).GetAsync("/test-support/staff-page");

        foreach (var response in new[] { anonymous, customer })
        {
            Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
            Assert.Equal("/admin/login", response.Headers.Location?.AbsolutePath);
        }
    }

    [Fact]
    public async Task Cashier_CanOpenAStaffPage()
    {
        var response = await (await CashierAsync()).GetAsync("/test-support/staff-page");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task UnsafeStaffApiCalls_NeedTheAntiforgeryTokenIssuedByMe()
    {
        var client = await CashierAsync();
        var token = (await client.GetFromJsonAsync<JsonElement>("/api/admin/me")).GetProperty("antiforgeryToken").GetString()!;

        var without = await client.PostAsync("/api/admin/test-support/change", null);
        var forged = await PostWithTokenAsync(client, "not-a-real-token");
        var with = await PostWithTokenAsync(client, token);

        Assert.Equal(HttpStatusCode.BadRequest, without.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, forged.StatusCode);
        Assert.Equal(HttpStatusCode.OK, with.StatusCode);
    }

    [Fact]
    public async Task AnAntiforgeryTokenFromOneStaffSession_IsRejectedForAnother()
    {
        var other = await CashierAsync();
        var token = (await other.GetFromJsonAsync<JsonElement>("/api/admin/me")).GetProperty("antiforgeryToken").GetString()!;
        var manager = await ManagerAsync();
        await manager.GetAsync("/api/admin/me");

        var response = await PostWithTokenAsync(manager, token);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    private static Task<HttpResponseMessage> PostWithTokenAsync(HttpClient client, string token)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, "/api/admin/test-support/change");
        request.Headers.Add(Web.Controllers.Admin.AdminApiController.AntiforgeryHeaderName, token);
        return client.SendAsync(request);
    }
}

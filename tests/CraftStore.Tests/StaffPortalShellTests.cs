using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using CraftStore.Web.Controllers.Admin;

namespace CraftStore.Tests;

/// <summary>
/// The Staff Portal gate: the SPA under <c>/admin</c> is served only to signed-in Staff, with no-store caching, and its
/// files are not reachable from the public static root. Real logins through the fixture.
/// </summary>
public class StaffPortalShellTests : IClassFixture<CraftStoreWebApplicationFactory>
{
    private readonly CraftStoreWebApplicationFactory _factory;

    public StaffPortalShellTests(CraftStoreWebApplicationFactory factory) => _factory = factory;

    private async Task<HttpClient> CashierAsync()
    {
        var client = _factory.CreateBrowser();
        await client.LoginStaffAsync(StaffAuthTests.SeededCashierEmail, StaffAuthTests.SeededCashierPassword);
        return client;
    }

    private async Task<HttpClient> CustomerAsync(string email)
    {
        await _factory.SeedCustomerAsync(email, "pw-for-a-customer");
        var client = _factory.CreateBrowser();
        await client.LoginCustomerAsync(email, "pw-for-a-customer");
        return client;
    }

    public static TheoryData<string> GatedPaths => new()
    {
        "/admin",
        "/admin/",
        "/admin/index.html",
        "/admin/js/api.js",
        "/admin/admin.css"
    };

    [Theory]
    [MemberData(nameof(GatedPaths))]
    public async Task Anonymous_IsRedirectedToTheStaffLogin(string path)
    {
        var response = await _factory.CreateBrowser().GetAsync(path);

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Equal("/admin/login", response.Headers.Location?.AbsolutePath);
    }

    [Theory]
    [MemberData(nameof(GatedPaths))]
    public async Task CustomerCookie_IsRedirectedToTheStaffLogin(string path)
    {
        var customer = await CustomerAsync("customer-at-the-portal@example.com");

        var response = await customer.GetAsync(path);

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Equal("/admin/login", response.Headers.Location?.AbsolutePath);
    }

    [Theory]
    [InlineData("/admin")]
    [InlineData("/admin/")]
    [InlineData("/admin/index.html")]
    public async Task Cashier_GetsTheSpaIndexWithNoStore(string path)
    {
        var response = await (await CashierAsync()).GetAsync(path);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("text/html", response.Content.Headers.ContentType?.MediaType);
        Assert.Contains("no-store", response.Headers.CacheControl?.ToString());
        Assert.Contains("id=\"app\"", await response.Content.ReadAsStringAsync());
    }

    [Theory]
    [InlineData("/admin/js/api.js", "text/javascript")]
    [InlineData("/admin/admin.css", "text/css")]
    public async Task Cashier_GetsPortalAssetsWithNoStore(string path, string contentType)
    {
        var response = await (await CashierAsync()).GetAsync(path);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(contentType, response.Content.Headers.ContentType?.MediaType);
        Assert.Contains("no-store", response.Headers.CacheControl?.ToString());
    }

    [Fact]
    public async Task Index_MountsTheSharedChatWidgetFromThePublicStaticRoot()
    {
        var cashier = await CashierAsync();
        var html = await (await cashier.GetAsync("/admin/")).Content.ReadAsStringAsync();

        Assert.Contains("/css/tokens.css", html);
        Assert.Contains("/css/chat-widget.css", html);
        Assert.Contains("/js/chat-widget.js", html);

        // The shared assets themselves are public, not part of the gate.
        var anonymous = _factory.CreateBrowser();
        Assert.Equal(HttpStatusCode.OK, (await anonymous.GetAsync("/css/tokens.css")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await anonymous.GetAsync("/js/chat-widget.js")).StatusCode);
    }

    [Fact]
    public async Task UnknownPortalFile_IsNotFoundForStaffAndNeverFallsBackToTheIndex()
    {
        var response = await (await CashierAsync()).GetAsync("/admin/js/nope.js");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task PortalFiles_CannotBeEscapedViaPathTraversal()
    {
        var cashier = await CashierAsync();

        foreach (var path in new[] { "/admin/%2e%2e/appsettings.json", "/admin/..%2fappsettings.json", "/admin/%2e%2e%2fappsettings.json" })
        {
            var response = await cashier.GetAsync(path);
            Assert.NotEqual(HttpStatusCode.OK, response.StatusCode);
        }
    }

    [Fact]
    public async Task LoginAndLogout_RemainReachableWithoutTheGate()
    {
        var anonymous = _factory.CreateBrowser();

        Assert.Equal(HttpStatusCode.OK, (await anonymous.GetAsync("/admin/login")).StatusCode);
        // Logout GET just redirects to the login page (no gate redirect loop).
        var logout = await anonymous.GetAsync("/admin/logout");
        Assert.Equal(HttpStatusCode.Redirect, logout.StatusCode);
        Assert.Equal("/admin/login", logout.Headers.Location?.OriginalString);
    }

    [Theory]
    [InlineData("/AdminApp/index.html")]
    [InlineData("/AdminApp/js/api.js")]
    [InlineData("/index.html")]
    [InlineData("/js/api.js")]
    [InlineData("/js/app.js")]
    [InlineData("/admin.css")]
    [InlineData("/css/admin.css")]
    public async Task PortalFiles_AreNotReachableFromThePublicStaticRoot(string path)
    {
        var cashier = await CashierAsync();

        Assert.Equal(HttpStatusCode.NotFound, (await _factory.CreateBrowser().GetAsync(path)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await cashier.GetAsync(path)).StatusCode);
    }

    [Fact]
    public async Task Logout_EndsTheStaffSession_AndNeedsTheAntiforgeryToken()
    {
        var client = await CashierAsync();
        var token = (await client.GetFromJsonAsync<JsonElement>("/api/admin/me")).GetProperty("antiforgeryToken").GetString()!;

        var without = await client.PostAsync("/api/admin/logout", null);
        Assert.Equal(HttpStatusCode.BadRequest, without.StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/api/admin/me")).StatusCode);

        var request = new HttpRequestMessage(HttpMethod.Post, "/api/admin/logout");
        request.Headers.Add(AdminApiController.AntiforgeryHeaderName, token);
        var with = await client.SendAsync(request);

        Assert.Equal(HttpStatusCode.NoContent, with.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/admin/me")).StatusCode);
        Assert.Equal(HttpStatusCode.Redirect, (await client.GetAsync("/admin/")).StatusCode);
    }
}

using System.Net;
using System.Net.Http.Json;

namespace CraftStore.Tests;

public class CustomerAuthTests : IClassFixture<CraftStoreWebApplicationFactory>
{
    private const string CustomerCookieName = "CraftStore.Customer";

    private readonly CraftStoreWebApplicationFactory _factory;

    public CustomerAuthTests(CraftStoreWebApplicationFactory factory) => _factory = factory;

    private static Dictionary<string, string> RegistrationFields(string email, string password, string? confirm = null, string name = "Sam Shopper") => new()
    {
        ["Input.Name"] = name,
        ["Input.Email"] = email,
        ["Input.Password"] = password,
        ["Input.ConfirmPassword"] = confirm ?? password
    };

    private static string? CustomerSetCookie(HttpResponseMessage response) =>
        response.SetCookieHeaders().FirstOrDefault(c => c.StartsWith(CustomerCookieName + "="));

    private static async Task<string> BodyAsync(HttpResponseMessage response) =>
        WebUtility.HtmlDecode(await response.Content.ReadAsStringAsync());

    [Fact]
    public async Task Register_WithValidDetails_SignsTheVisitorInAndRedirectsHome()
    {
        var client = _factory.CreateBrowser();

        var response = await client.SubmitFormAsync("/Account/Register",
            RegistrationFields("new-shopper@example.com", "a-long-enough-password"));

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.NotNull(CustomerSetCookie(response));
        var home = await BodyAsync(await client.GetAsync("/"));
        Assert.Contains("Sam Shopper", home);
        Assert.DoesNotContain("new-shopper@example.com", home);   // the name replaces the email in the top bar
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public async Task Register_WithoutAName_ShowsAnErrorAndSignsNobodyIn(string name)
    {
        var client = _factory.CreateBrowser();

        var response = await client.SubmitFormAsync("/Account/Register",
            RegistrationFields("nameless@example.com", "a-long-enough-password", name: name));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("Enter your name.", await BodyAsync(response));
        Assert.Null(CustomerSetCookie(response));
    }

    [Fact]
    public async Task Register_WithATooLongName_ShowsAnErrorAndSignsNobodyIn()
    {
        var client = _factory.CreateBrowser();

        var response = await client.SubmitFormAsync("/Account/Register",
            RegistrationFields("long-name@example.com", "a-long-enough-password", name: new string('a', 101)));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("Name must be 100 characters or fewer.", await BodyAsync(response));
        Assert.Null(CustomerSetCookie(response));
    }

    [Fact]
    public async Task Register_TrimsTheNameBeforeStoringIt()
    {
        var client = _factory.CreateBrowser();
        await client.SubmitFormAsync("/Account/Register",
            RegistrationFields("trimmed@example.com", "a-long-enough-password", name: "  Grace Hopper  "));

        var home = await BodyAsync(await client.GetAsync("/"));

        Assert.Contains(">Hello, Grace Hopper<", home);   // trimmed: no stray spaces around the name
    }

    [Fact]
    public async Task Register_PageAsksForAName()
    {
        var html = await BodyAsync(await _factory.CreateBrowser().GetAsync("/Account/Register"));

        Assert.Contains("name=\"Input.Name\"", html);
    }

    [Fact]
    public async Task Register_StoresAHashedPasswordSoTheNewCustomerCanLogInAgain()
    {
        await _factory.CreateBrowser().SubmitFormAsync("/Account/Register",
            RegistrationFields("returning-shopper@example.com", "a-long-enough-password"));

        var freshBrowser = _factory.CreateBrowser();
        var response = await freshBrowser.LoginCustomerAsync("returning-shopper@example.com", "a-long-enough-password");

        Assert.NotNull(CustomerSetCookie(response));
    }

    [Fact]
    public async Task Register_WithAnEmailAlreadyInUse_ShowsAnErrorAndSignsNobodyIn()
    {
        await _factory.SeedCustomerAsync("taken@example.com", "existing-password");
        var client = _factory.CreateBrowser();

        var response = await client.SubmitFormAsync("/Account/Register",
            RegistrationFields("taken@example.com", "another-password"));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("An account with that email already exists.", await BodyAsync(response));
        Assert.Null(CustomerSetCookie(response));
    }

    [Theory]
    [InlineData("short", "short", "at least 8 characters")]
    [InlineData("a-long-enough-password", "something-different", "Passwords do not match")]
    public async Task Register_WithInvalidPassword_ShowsTheProblemAndSignsNobodyIn(string password, string confirm, string expectedMessage)
    {
        var client = _factory.CreateBrowser();

        var response = await client.SubmitFormAsync("/Account/Register",
            RegistrationFields("invalid-password@example.com", password, confirm));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains(expectedMessage, await BodyAsync(response));
        Assert.Null(CustomerSetCookie(response));
    }

    [Fact]
    public async Task Login_WithCorrectCredentials_SignsInAndRedirectsHome()
    {
        await _factory.SeedCustomerAsync("login-shopper@example.com", "pw-for-login-shopper", name: "Login Shopper");
        var client = _factory.CreateBrowser();

        var response = await client.LoginCustomerAsync("login-shopper@example.com", "pw-for-login-shopper");

        Assert.Equal("/", response.Headers.Location?.OriginalString);
        var home = await BodyAsync(await client.GetAsync("/"));
        Assert.Contains("Login Shopper", home);
        Assert.Contains("Hello, Login Shopper", home);
        Assert.DoesNotContain("login-shopper@example.com", home);
        Assert.Contains("Log out", home);
    }

    [Fact]
    public async Task Login_ForAnAccountWithNoNameOnFile_FallsBackToShowingTheEmail()
    {
        await _factory.SeedCustomerAsync("legacy@example.com", "pw-for-legacy-shopper", name: "");
        var client = _factory.CreateBrowser();

        await client.LoginCustomerAsync("legacy@example.com", "pw-for-legacy-shopper");

        var home = await BodyAsync(await client.GetAsync("/"));
        Assert.Contains("legacy@example.com", home);
    }

    [Fact]
    public async Task Login_WithAWrongPassword_ShowsAnErrorAndSetsNoCookie()
    {
        await _factory.SeedCustomerAsync("wrong-pw@example.com", "the-real-password");
        var client = _factory.CreateBrowser();

        var response = await client.SubmitFormAsync("/Account/Login", new Dictionary<string, string>
        {
            ["Input.Email"] = "wrong-pw@example.com",
            ["Input.Password"] = "not-the-password"
        });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("Invalid email or password.", await BodyAsync(response));
        Assert.Null(CustomerSetCookie(response));
    }

    [Fact]
    public async Task Login_ReturnUrl_IsHonouredWhenLocalAndIgnoredWhenExternal()
    {
        await _factory.SeedCustomerAsync("return-url@example.com", "pw-for-return-url");
        var fields = new Dictionary<string, string>
        {
            ["Input.Email"] = "return-url@example.com",
            ["Input.Password"] = "pw-for-return-url"
        };

        var local = await _factory.CreateBrowser().SubmitFormAsync(
            "/Account/Login", new Dictionary<string, string>(fields) { ["ReturnUrl"] = "/SearchResults" });
        var external = await _factory.CreateBrowser().SubmitFormAsync(
            "/Account/Login", new Dictionary<string, string>(fields) { ["ReturnUrl"] = "https://evil.example/phish" });

        Assert.Equal("/SearchResults", local.Headers.Location?.OriginalString);
        Assert.Equal("/", external.Headers.Location?.OriginalString);
    }

    [Fact]
    public async Task Login_WithoutAnAntiforgeryToken_IsRejected()
    {
        await _factory.SeedCustomerAsync("csrf@example.com", "pw-for-csrf-shopper");
        var client = _factory.CreateBrowser();

        var response = await client.PostAsync("/Account/Login", new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["Input.Email"] = "csrf@example.com",
            ["Input.Password"] = "pw-for-csrf-shopper"
        }));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Null(CustomerSetCookie(response));
    }

    [Fact]
    public async Task Logout_ClearsTheSessionAndTheHeaderOffersLoginAgain()
    {
        await _factory.SeedCustomerAsync("logout@example.com", "pw-for-logout-shopper");
        var client = _factory.CreateBrowser();
        await client.LoginCustomerAsync("logout@example.com", "pw-for-logout-shopper");

        // The logout button lives in the shared header, so its antiforgery token comes from any page.
        var response = await client.SubmitFormAsync("/", new Dictionary<string, string>(), postUrl: "/Account/Logout");

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        var cleared = CustomerSetCookie(response);
        Assert.NotNull(cleared);
        Assert.Contains("expires=Thu, 01 Jan 1970", cleared, StringComparison.OrdinalIgnoreCase);
        var home = await BodyAsync(await client.GetAsync("/"));
        Assert.DoesNotContain("logout@example.com", home);
        Assert.Contains("Hello, sign in", home);
        Assert.Contains("/Account/Login", home);
    }

    [Fact]
    public async Task Login_PageOffersToCreateAnAccountInstead()
    {
        var html = await BodyAsync(await _factory.CreateBrowser().GetAsync("/Account/Login"));

        Assert.Contains("Create one", html);
        Assert.Contains("href=\"/Account/Register", html);
    }

    [Fact]
    public async Task Logout_WithoutAnAntiforgeryToken_IsRejectedAndKeepsTheSession()
    {
        await _factory.SeedCustomerAsync("csrf-logout@example.com", "pw-for-csrf-logout", name: "Csrf Logout Shopper");
        var client = _factory.CreateBrowser();
        await client.LoginCustomerAsync("csrf-logout@example.com", "pw-for-csrf-logout");

        var response = await client.PostAsync("/Account/Logout", new FormUrlEncodedContent(new Dictionary<string, string>()));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains("Csrf Logout Shopper", await BodyAsync(await client.GetAsync("/")));
    }

    [Fact]
    public async Task CustomerCookie_IsHttpOnlySecureSameSiteLaxAndLivesFourteenDays()
    {
        await _factory.SeedCustomerAsync("cookie@example.com", "pw-for-cookie-shopper");
        var client = _factory.CreateBrowser();

        var response = await client.LoginCustomerAsync("cookie@example.com", "pw-for-cookie-shopper");

        var cookie = CustomerSetCookie(response);
        Assert.NotNull(cookie);
        var attributes = cookie.Split(';').Select(a => a.Trim()).ToList();
        Assert.Contains("httponly", attributes, StringComparer.OrdinalIgnoreCase);
        Assert.Contains("secure", attributes, StringComparer.OrdinalIgnoreCase);
        Assert.Contains("samesite=lax", attributes, StringComparer.OrdinalIgnoreCase);

        var expiresText = attributes.Single(a => a.StartsWith("expires=", StringComparison.OrdinalIgnoreCase))["expires=".Length..];
        var expires = DateTimeOffset.Parse(expiresText);
        var lifetime = expires - DateTimeOffset.UtcNow;
        Assert.InRange(lifetime.TotalDays, 13.99, 14.01);
    }

    [Fact]
    public async Task AnonymousApiCall_GetsA401NotARedirectToTheLoginPage()
    {
        var response = await _factory.CreateBrowser().GetAsync("/api/test-support/protected");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Null(response.Headers.Location);
    }

    [Fact]
    public async Task ApiCall_WithACustomerLogin_IsAuthenticated()
    {
        await _factory.SeedCustomerAsync("api-shopper@example.com", "pw-for-api-shopper");
        var client = _factory.CreateBrowser();
        await client.LoginCustomerAsync("api-shopper@example.com", "pw-for-api-shopper");

        var response = await client.GetAsync("/api/test-support/protected");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task CustomerJsonEndpoints_AreGone()
    {
        var client = _factory.CreateBrowser();

        var register = await client.PostAsJsonAsync("/api/auth/register", new { email = "x@example.com", password = "pw-123456" });
        var login = await client.PostAsJsonAsync("/api/auth/login", new { email = "x@example.com", password = "pw-123456" });

        Assert.Equal(HttpStatusCode.NotFound, register.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, login.StatusCode);
    }
}

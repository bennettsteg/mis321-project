using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace CraftStore.Tests;

/// <summary>The antiforgery cookie is HttpOnly and sent over HTTPS only, whatever scheme the request arrived on.</summary>
public class AntiforgeryCookieTests : IClassFixture<CraftStoreWebApplicationFactory>
{
    private readonly CraftStoreWebApplicationFactory _factory;

    public AntiforgeryCookieTests(CraftStoreWebApplicationFactory factory) => _factory = factory;

    [Fact]
    public void AntiforgeryCookie_IsHttpOnlyAndAlwaysSecure()
    {
        var cookie = _factory.Services.GetRequiredService<IOptions<AntiforgeryOptions>>().Value.Cookie;

        Assert.True(cookie.HttpOnly);
        Assert.Equal(CookieSecurePolicy.Always, cookie.SecurePolicy);
    }

    [Fact]
    public async Task FormPage_IssuesTheAntiforgeryCookieMarkedSecureAndHttpOnly()
    {
        var response = await _factory.CreateBrowser().GetAsync("/Account/Login");

        var cookie = Assert.Single(response.SetCookieHeaders(), c => c.StartsWith(".AspNetCore.Antiforgery."));
        Assert.Contains("secure", cookie, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("httponly", cookie, StringComparison.OrdinalIgnoreCase);
    }
}

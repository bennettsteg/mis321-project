using System.Net;

namespace CraftStore.Tests;

public class ReturnsPageTests : IClassFixture<CraftStoreWebApplicationFactory>
{
    private readonly CraftStoreWebApplicationFactory _factory;

    public ReturnsPageTests(CraftStoreWebApplicationFactory factory) => _factory = factory;

    private async Task<string> GetHtmlAsync(string url)
    {
        var response = await _factory.CreateBrowser().GetAsync(url);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return WebUtility.HtmlDecode(await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Returns_ShowsTheSeededReturnAndExchangePolicies()
    {
        var html = await GetHtmlAsync("/Returns");

        Assert.Contains("Return Policy", html);
        Assert.Contains("Items may be returned within 30 days of purchase", html);
        Assert.Contains("Exchange Policy", html);
        Assert.Contains("No restocking fee applies to exchanges.", html);
    }

    [Fact]
    public async Task Returns_ListsReturnPolicyBeforeExchangePolicy()
    {
        var html = await GetHtmlAsync("/Returns");

        Assert.True(html.IndexOf("Return Policy", StringComparison.Ordinal) < html.IndexOf("Exchange Policy", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Returns_ExplainsHowToStartAReturn()
    {
        var html = await GetHtmlAsync("/Returns");

        Assert.Contains("How to make a return", html);
        Assert.Contains("order confirmation code", html);
    }

    [Fact]
    public async Task Returns_SharesTheLayoutAndLoadsItsStylesheet()
    {
        var html = await GetHtmlAsync("/Returns");

        Assert.Contains("top-bar", html);
        Assert.Contains("site-footer", html);
        Assert.Contains("/js/chat-widget.js", html);
        Assert.Contains("/css/returns.css", html);
    }

    [Theory]
    [InlineData("/")]
    [InlineData("/SearchResults")]
    public async Task TopBar_ReturnsAndOrdersLeadsSignedOutVisitorsToTheOrdersAndReturnsPage(string url)
    {
        var html = await GetHtmlAsync(url);

        Assert.Contains("class=\"top-bar__returns\" href=\"/Orders\"", html);
        Assert.Contains("& Orders", html);
    }

    [Fact]
    public async Task TopBar_ReturnsAndOrdersLeadsSignedInCustomersToTheSamePage()
    {
        await _factory.SeedCustomerAsync("returns-nav@example.com", "pw-for-returns-nav");
        var browser = _factory.CreateBrowser();
        await browser.LoginCustomerAsync("returns-nav@example.com", "pw-for-returns-nav");

        var html = WebUtility.HtmlDecode(await (await browser.GetAsync("/")).Content.ReadAsStringAsync());

        Assert.Contains("class=\"top-bar__returns\" href=\"/Orders\"", html);
    }

    [Theory]
    [InlineData("/")]
    [InlineData("/SearchResults")]
    [InlineData("/Cart")]
    public async Task Footer_ListsTheReturnsPolicyOnEveryPage(string url)
    {
        var html = await GetHtmlAsync(url);

        var footer = System.Text.RegularExpressions.Regex.Match(html, @"<footer class=""site-footer"">.*?</footer>", System.Text.RegularExpressions.RegexOptions.Singleline).Value;
        Assert.Contains("href=\"/Returns\"", footer);
        Assert.Contains("Returns & exchanges policy", footer);
    }
}

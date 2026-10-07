using System.Net;
using System.Text.RegularExpressions;

namespace CraftStore.Tests;

public class StorefrontCatalogTests : IClassFixture<CraftStoreWebApplicationFactory>
{
    private readonly CraftStoreWebApplicationFactory _factory;

    public StorefrontCatalogTests(CraftStoreWebApplicationFactory factory) => _factory = factory;

    private async Task<string> GetHtmlAsync(string url)
    {
        var response = await _factory.CreateBrowser().GetAsync(url);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return WebUtility.HtmlDecode(await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Catalog_RendersSeededProductsWithoutScript()
    {
        var html = await GetHtmlAsync("/Catalog");

        Assert.Contains("Acrylic Paint Set (12 Colors)", html);
        Assert.Contains("$12.99", html);
        Assert.Contains("Aisle 5", html);
        Assert.Contains("Jewelry Wire Spool", html);
    }

    [Fact]
    public async Task Catalog_CategoryFilter_ShowsOnlyThatCategoryAndSelectsItInTheForm()
    {
        var html = await GetHtmlAsync("/Catalog?categoryId=2");

        Assert.Contains("Wool Yarn Skein - Cream", html);
        Assert.DoesNotContain("Acrylic Paint Set (12 Colors)", html);
        Assert.Matches(new Regex(@"<option[^>]*value=""2""[^>]*selected", RegexOptions.IgnoreCase), html);
    }

    [Fact]
    public async Task Catalog_PriceRangeFilter_ShowsOnlyProductsInRangeAndReflectsBoundsInTheForm()
    {
        var html = await GetHtmlAsync("/Catalog?minPrice=10&maxPrice=15");

        Assert.Contains("Acrylic Paint Set (12 Colors)", html);   // 12.99
        Assert.Contains("Chunky Knit Yarn - Grey", html);          // 14.00
        Assert.DoesNotContain("Watercolor Tube Set", html);        // 24.50
        Assert.DoesNotContain("Felt Sheets (Assorted Colors)", html); // 5.50
        Assert.Matches(new Regex(@"name=""minPrice""[^>]*value=""10"""), html);
        Assert.Matches(new Regex(@"name=""maxPrice""[^>]*value=""15"""), html);
    }

    [Fact]
    public async Task Catalog_InStockOnly_HidesOutOfStockProductsAndChecksTheBox()
    {
        var all = await GetHtmlAsync("/Catalog");
        var inStock = await GetHtmlAsync("/Catalog?inStockOnly=true");

        Assert.Contains("Cotton Yarn Skein - Blue", all);
        Assert.DoesNotContain("Cotton Yarn Skein - Blue", inStock);
        Assert.Matches(new Regex(@"name=""inStockOnly""[^>]*checked", RegexOptions.IgnoreCase), inStock);
        Assert.DoesNotMatch(new Regex(@"name=""inStockOnly""[^>]*checked", RegexOptions.IgnoreCase), all);
    }

    [Fact]
    public async Task Catalog_WhenNothingMatches_SaysSo()
    {
        var html = await GetHtmlAsync("/Catalog?minPrice=9999");

        Assert.Contains("No products match those filters.", html);
    }

    [Theory]
    [InlineData("/")]
    [InlineData("/Catalog")]
    public async Task EveryPage_SharesTheLayoutWithHeaderFooterAndChatWidget(string url)
    {
        var html = await GetHtmlAsync(url);

        Assert.Contains("global-nav", html);
        Assert.Contains("site-footer", html);
        Assert.Contains("/js/chat-widget.js", html);
        Assert.Contains("/css/tokens.css", html);
    }

    [Fact]
    public async Task Landing_LinksEachCategoryToTheFilteredCatalog()
    {
        var html = await GetHtmlAsync("/");

        Assert.Contains("/Catalog?categoryId=1", html);
        Assert.Contains("Paint", html);
    }

    [Fact]
    public async Task ChatWidgetScript_IsServedFromTheSameOriginAndPostsToRelativeChatEndpoint()
    {
        var js = await GetHtmlAsync("/js/chat-widget.js");

        Assert.Contains("\"/api/chat\"", js);
        Assert.DoesNotContain("localhost", js);
        Assert.Contains("sessionStorage", js);
    }

    [Fact]
    public async Task OldProductsJsonEndpoint_IsGone()
    {
        var response = await _factory.CreateBrowser().GetAsync("/api/products");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }
}

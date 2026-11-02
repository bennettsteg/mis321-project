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

        Assert.Contains("Paint Brush Variety Pack", html);
        Assert.Contains("$18.31", html);
        Assert.Contains("Aisle 5", html);
        Assert.Contains("Floral Pick Assortment - Deluxe", html); // id 100, last Category (Floral & Garden)
    }

    [Fact]
    public async Task Catalog_CategoryFilter_ShowsOnlyThatCategoryAndSelectsItInTheForm()
    {
        var html = await GetHtmlAsync("/Catalog?categoryId=2");

        Assert.Contains("Wool Yarn Skein", html);
        Assert.DoesNotContain("Paint Brush Variety Pack", html);
        Assert.Matches(new Regex(@"<option[^>]*value=""2""[^>]*selected", RegexOptions.IgnoreCase), html);
    }

    [Fact]
    public async Task Catalog_PriceRangeFilter_ShowsOnlyProductsInRangeAndReflectsBoundsInTheForm()
    {
        var html = await GetHtmlAsync("/Catalog?minPrice=10&maxPrice=15");

        Assert.Contains("Satin Ribbon Fabric Pack", html);   // 14.96
        Assert.Contains("Sandpaper Variety Pack", html);     // 13.62
        Assert.DoesNotContain("Metallic Paint Pen Set", html);  // 58.63
        Assert.DoesNotContain("Novelty Eyelash Yarn", html);    // 4.79
        Assert.Matches(new Regex(@"name=""minPrice""[^>]*value=""10"""), html);
        Assert.Matches(new Regex(@"name=""maxPrice""[^>]*value=""15"""), html);
    }

    [Fact]
    public async Task Catalog_InStockOnly_HidesOutOfStockProductsAndChecksTheBox()
    {
        var all = await GetHtmlAsync("/Catalog");
        var inStock = await GetHtmlAsync("/Catalog?inStockOnly=true");

        Assert.Contains("Puffy Paint Set", all);          // id 4, StockQuantity == 0 in the standard catalog
        Assert.DoesNotContain("Puffy Paint Set", inStock);
        Assert.Matches(new Regex(@"name=""inStockOnly""[^>]*checked", RegexOptions.IgnoreCase), inStock);
        Assert.DoesNotMatch(new Regex(@"name=""inStockOnly""[^>]*checked", RegexOptions.IgnoreCase), all);
    }

    [Fact]
    public async Task Catalog_ShowsAllHundredProductsAcrossAllTenCategories()
    {
        var html = await GetHtmlAsync("/Catalog");

        Assert.Equal(100, Regex.Matches(html, "product-card__name\">").Count);
        Assert.Equal(10, Regex.Matches(html, "<option value=\"\\d+\"").Count); // one <option> per Category, plus "All categories"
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

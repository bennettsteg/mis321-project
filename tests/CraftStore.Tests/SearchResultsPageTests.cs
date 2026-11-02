using System.Net;
using System.Text.RegularExpressions;

namespace CraftStore.Tests;

/// <summary>
/// HTTP-level tests for the Search Results Page (GLOSSARY.md): the renamed/extended `/SearchResults` Razor Page.
/// Filter/search state lives entirely in the query string, so "survives reload" is proven by re-requesting the same
/// URL and getting the same rendered state back - there is no server-side session to lose.
/// </summary>
public class SearchResultsPageTests : IClassFixture<CraftStoreWebApplicationFactory>
{
    private readonly CraftStoreWebApplicationFactory _factory;

    public SearchResultsPageTests(CraftStoreWebApplicationFactory factory) => _factory = factory;

    private async Task<string> GetHtmlAsync(string url)
    {
        var response = await _factory.CreateBrowser().GetAsync(url);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return WebUtility.HtmlDecode(await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task SearchResults_RendersSeededProductsWithoutScript()
    {
        var html = await GetHtmlAsync("/SearchResults");

        Assert.Contains("Paint Brush Variety Pack", html);
        Assert.Contains("$18.31", html);
        Assert.Contains("Aisle 5", html);
        Assert.Contains("Floral Pick Assortment - Deluxe", html); // id 100, last Category (Floral & Garden)
    }

    [Fact]
    public async Task SearchResults_CategoryFilter_ShowsOnlyThatCategoryAndSelectsItInTheForm()
    {
        var html = await GetHtmlAsync("/SearchResults?categoryId=2");

        Assert.Contains("Wool Yarn Skein", html);
        Assert.DoesNotContain("Paint Brush Variety Pack", html);
        Assert.Matches(new Regex(@"<option[^>]*value=""2""[^>]*selected", RegexOptions.IgnoreCase), html);
    }

    [Fact]
    public async Task SearchResults_PriceRangeFilter_ShowsOnlyProductsInRangeAndReflectsBoundsInTheForm()
    {
        var html = await GetHtmlAsync("/SearchResults?minPrice=10&maxPrice=15");

        Assert.Contains("Satin Ribbon Fabric Pack", html);   // 14.96
        Assert.Contains("Sandpaper Variety Pack", html);     // 13.62
        Assert.DoesNotContain("Metallic Paint Pen Set", html);  // 58.63
        Assert.DoesNotContain("Novelty Eyelash Yarn", html);    // 4.79
        Assert.Matches(new Regex(@"name=""minPrice""[^>]*value=""10"""), html);
        Assert.Matches(new Regex(@"name=""maxPrice""[^>]*value=""15"""), html);
    }

    [Fact]
    public async Task SearchResults_InStockOnly_HidesOutOfStockProductsAndChecksTheBox()
    {
        var all = await GetHtmlAsync("/SearchResults");
        var inStock = await GetHtmlAsync("/SearchResults?inStockOnly=true");

        Assert.Contains("Puffy Paint Set", all);          // id 4, StockQuantity == 0 in the standard catalog
        Assert.DoesNotContain("Puffy Paint Set", inStock);
        Assert.Matches(new Regex(@"name=""inStockOnly""[^>]*checked", RegexOptions.IgnoreCase), inStock);
        Assert.DoesNotMatch(new Regex(@"name=""inStockOnly""[^>]*checked", RegexOptions.IgnoreCase), all);
    }

    [Fact]
    public async Task SearchResults_ShowsAllHundredProductsAcrossAllTenCategoriesWithTheirCount()
    {
        var html = await GetHtmlAsync("/SearchResults");

        Assert.Equal(100, Regex.Matches(html, "product-card__name\">").Count);

        // Scoped to the filter sidebar's own Category select - the top bar's Search box carries its own
        // independent Category select, so counting <option value="\d+"> across the whole page would double-count.
        var sidebarSelect = Regex.Match(html, @"<select id=""category-filter""[^>]*>.*?</select>", RegexOptions.Singleline).Value;
        Assert.Equal(10, Regex.Matches(sidebarSelect, "<option value=\"\\d+\"").Count); // one <option> per Category, plus "All categories"
        Assert.Contains("100 results", html);
    }

    [Fact]
    public async Task SearchResults_WhenNothingMatchesTheFilters_SaysSo()
    {
        var html = await GetHtmlAsync("/SearchResults?minPrice=9999");

        Assert.Contains("No products match those filters.", html);
        Assert.Contains("0 results", html);
    }

    [Theory]
    [InlineData("brush variety", "Paint Brush Variety Pack")]  // matches via Name
    [InlineData("PIGMENTWORKS", "Paint Brush Variety Pack")]   // matches via Brand, case-insensitive
    [InlineData("knitting and crochet", "Wool Yarn Skein")]    // matches via Description
    [InlineData("Beads & Jewelry", "Pendant Tray Kit")]        // matches via Category name
    public async Task SearchResults_SearchText_MatchesNameBrandDescriptionAndCategoryCaseInsensitively(string searchText, string expectedProductName)
    {
        var html = await GetHtmlAsync($"/SearchResults?searchText={Uri.EscapeDataString(searchText)}");

        Assert.Contains(expectedProductName, html);
        Assert.DoesNotContain("Floral Pick Assortment - Deluxe", html); // unrelated Product never matches these terms
    }

    [Fact]
    public async Task SearchResults_SearchText_CombinesWithCategoryFilter()
    {
        var matchingCategory = await GetHtmlAsync("/SearchResults?searchText=paint&categoryId=1");
        var otherCategory = await GetHtmlAsync("/SearchResults?searchText=paint&categoryId=2");

        Assert.Contains("Paint Brush Variety Pack", matchingCategory);
        Assert.Contains("No products match", otherCategory);
        Assert.DoesNotContain("Paint Brush Variety Pack", otherCategory);
    }

    [Fact]
    public async Task SearchResults_SearchText_CombinesWithPriceRangeFilter()
    {
        var html = await GetHtmlAsync("/SearchResults?searchText=paint&minPrice=50&maxPrice=60");

        Assert.Contains("Metallic Paint Pen Set", html);    // 58.63
        Assert.Contains("Craft Paint Pouring Kit", html);   // 55.59
        Assert.DoesNotContain("Paint Brush Variety Pack", html); // 18.31, below minPrice
        Assert.DoesNotContain("Chalk Paint Sampler", html);      // 33.76, below minPrice
    }

    [Fact]
    public async Task SearchResults_SearchText_CombinesWithInStockOnlyFilter()
    {
        var html = await GetHtmlAsync("/SearchResults?searchText=paint&inStockOnly=true");

        Assert.Contains("Paint Brush Variety Pack", html);
        Assert.DoesNotContain("Puffy Paint Set", html); // StockQuantity == 0
    }

    [Fact]
    public async Task SearchResults_SearchText_WhenNothingMatches_ShowsAFriendlyMessage()
    {
        var html = await GetHtmlAsync("/SearchResults?searchText=zzz-no-such-product-zzz");

        Assert.Contains("No products match", html);
        Assert.Contains("zzz-no-such-product-zzz", html);
        Assert.Contains("0 results", html);
    }

    [Fact]
    public async Task SearchResults_SearchText_StaysInTheSearchFieldAndSurvivesReload()
    {
        var url = "/SearchResults?searchText=Paint+Brush&categoryId=1";

        var firstLoad = await GetHtmlAsync(url);
        var reload = await GetHtmlAsync(url); // same query string, independent request - simulates reload/back

        foreach (var html in new[] { firstLoad, reload })
        {
            Assert.Matches(new Regex(@"name=""searchText""[^>]*value=""Paint Brush"""), html);
            Assert.Matches(new Regex(@"<option[^>]*value=""1""[^>]*selected", RegexOptions.IgnoreCase), html);
            Assert.Contains("Paint Brush Variety Pack", html);
        }
    }

    [Theory]
    [InlineData("/")]
    [InlineData("/SearchResults")]
    [InlineData("/Cart")]
    public async Task EveryPage_SharesTheLayoutWithHeaderFooterAndChatWidget(string url)
    {
        var html = await GetHtmlAsync(url);

        Assert.Contains("top-bar", html);
        Assert.Contains("site-footer", html);
        Assert.Contains("/js/chat-widget.js", html);
        Assert.Contains("/css/tokens.css", html);
    }

    [Fact]
    public async Task Landing_LinksEachCategoryToTheFilteredSearchResults()
    {
        var html = await GetHtmlAsync("/");

        Assert.Contains("/SearchResults?categoryId=1", html);
        Assert.Contains("Paint", html);
    }

    [Theory]
    [InlineData("/")]
    [InlineData("/Cart")]
    public async Task TopBar_CategoryStrip_LinksEveryCategoryAndAnAllProductsLinkToSearchResults(string url)
    {
        var html = await GetHtmlAsync(url);

        Assert.Matches(new Regex(@"<nav class=""top-bar__categories""[^>]*>.*?</nav>", RegexOptions.Singleline), html);
        var strip = Regex.Match(html, @"<nav class=""top-bar__categories""[^>]*>(.*?)</nav>", RegexOptions.Singleline).Groups[1].Value;

        Assert.Contains("All products", strip);
        Assert.Equal(10, Regex.Matches(strip, "categoryId=\\d+").Count); // one top-bar link per seeded Category
    }

    [Fact]
    public async Task TopBar_Search_WithACategorySelected_SubmitsByGetToSearchResultsPreservingTextAndCategory()
    {
        var html = await GetHtmlAsync("/SearchResults?searchText=Paint+Brush&categoryId=1");

        var form = Regex.Match(html, @"<form class=""top-bar__search""[^>]*>.*?</form>", RegexOptions.Singleline).Value;
        Assert.NotEmpty(form);
        Assert.Contains("action=\"/SearchResults\"", form);
        Assert.Contains("method=\"get\"", form);
        Assert.Matches(new Regex(@"name=""searchText""[^>]*value=""Paint Brush"""), form);
        Assert.Matches(new Regex(@"<option[^>]*value=""1""[^>]*selected", RegexOptions.IgnoreCase), form);
    }

    [Fact]
    public async Task TopBar_Search_WithNoCategorySelected_StillSubmitsByGetToSearchResultsPreservingText()
    {
        var html = await GetHtmlAsync("/SearchResults?searchText=Paint+Brush");

        var form = Regex.Match(html, @"<form class=""top-bar__search""[^>]*>.*?</form>", RegexOptions.Singleline).Value;
        Assert.NotEmpty(form);
        Assert.Contains("action=\"/SearchResults\"", form);
        Assert.Matches(new Regex(@"name=""searchText""[^>]*value=""Paint Brush"""), form);
        Assert.DoesNotMatch(new Regex(@"<option[^>]*value=""\d+""[^>]*selected", RegexOptions.IgnoreCase), form);
    }

    [Theory]
    [InlineData("/")]
    [InlineData("/SearchResults")]
    [InlineData("/Cart")]
    public async Task TopBar_ShowsCartCountAndLoginRegisterLinksWhenSignedOut(string url)
    {
        var html = await GetHtmlAsync(url);

        Assert.Contains("top-bar__cart", html);
        Assert.Matches(new Regex(@"top-bar__cart""[^>]*>Cart \(\d+\)"), html);
        Assert.Contains("Log in", html);
        Assert.Contains("Register", html);
    }

    [Fact]
    public async Task TopBar_NarrowWidthAccountCollapse_UsesANativeDetailsElementWithNoScript()
    {
        var html = await GetHtmlAsync("/");

        // Pure-CSS collapse mechanism for <834px: a native <details>/<summary>, not a JS-driven menu.
        Assert.Matches(new Regex(@"<details class=""top-bar__account-menu""[^>]*>\s*<summary"), html);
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

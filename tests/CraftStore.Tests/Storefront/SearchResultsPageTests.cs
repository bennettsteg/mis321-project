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

        // id 100, last Category (Floral & Garden) - that Category has only 16 Products (fewer than one page of
        // 24, ticket #17), so filtering to it keeps this assertion independent of pagination/sort order.
        var floralCategory = await GetHtmlAsync("/SearchResults?categoryId=10");
        Assert.Contains("Floral Pick Assortment - Deluxe", floralCategory);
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
    public async Task SearchResults_ResultCards_LinkToTheProductDetailPage()
    {
        var html = await GetHtmlAsync("/SearchResults?categoryId=1");

        Assert.Matches(new Regex(@"<a class=""product-card__image-link"" href=""/Products/\d+"""), html);
        Assert.Matches(new Regex(@"<a class=""product-card__name-link"" href=""/Products/\d+"""), html);
    }

    [Fact]
    public async Task SearchResults_ShowsOnePageOfTheHundredProductsAcrossAllTenCategoriesWithTheirTotalCount()
    {
        var html = await GetHtmlAsync("/SearchResults");

        // 24 per page (ticket #17's pagination), but the count and Category list reflect the whole catalog.
        Assert.Equal(24, Regex.Matches(html, "product-card__name\">").Count);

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
    public async Task TopBar_Search_AfterFollowingACategoryLinkWithNoSearchYet_DoesNotPreselectThatCategory()
    {
        // Arriving via a bare Category link (the category strip, or a Landing Page category card) sets
        // categoryId with no searchText. The dropdown must not silently reflect that Category, or a shopper who
        // then types into the top-bar search box would unknowingly scope their search to it.
        var html = await GetHtmlAsync("/SearchResults?categoryId=1");

        var form = Regex.Match(html, @"<form class=""top-bar__search""[^>]*>.*?</form>", RegexOptions.Singleline).Value;
        Assert.NotEmpty(form);
        Assert.DoesNotMatch(new Regex(@"<option[^>]*value=""\d+""[^>]*selected", RegexOptions.IgnoreCase), form);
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
    public async Task TopBar_ShowsCartCountAndASignInBoxWhenSignedOut(string url)
    {
        var html = await GetHtmlAsync(url);

        Assert.Contains("top-bar__cart", html);
        Assert.Matches(new Regex(@"top-bar__cart-count"">\d+<"), html);
        Assert.Matches(new Regex(@"<a class=""top-bar__account-link"" href=""/Account/Login"">\s*<span class=""top-bar__line-small"">Hello, sign in<"), html);
        Assert.DoesNotContain("<details", html);   // signed out: no dropdown, the box itself is the login link
    }

    [Fact]
    public async Task TopBar_AccountMenu_IsANativeDetailsDropdownWithNoScript()
    {
        await _factory.SeedCustomerAsync("dropdown@example.com", "pw-for-dropdown");
        var browser = _factory.CreateBrowser();
        await browser.LoginCustomerAsync("dropdown@example.com", "pw-for-dropdown");
        var html = WebUtility.HtmlDecode(await (await browser.GetAsync("/")).Content.ReadAsStringAsync());

        // The signed-in Account dropdown is a native <details>/<summary>, not a JS-driven menu.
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

    // Sort tests (ticket #17). Expected orderings below are computed independently from
    // src/CraftStore.Web/Data/Catalog/standard-catalog.json, not derived from the sorting code itself.

    [Fact]
    public async Task SearchResults_DefaultSort_PutsFeaturedProductsBeforeNonFeaturedOnes()
    {
        var html = await GetHtmlAsync("/SearchResults"); // no "sort" param - Featured is the default

        // Id 13 ("Bamboo Yarn Skein") is Featured; Id 1 ("Paint Brush Variety Pack") is not. Both are on page one.
        Assert.True(html.IndexOf("Bamboo Yarn Skein") < html.IndexOf("Paint Brush Variety Pack"));
    }

    [Fact]
    public async Task SearchResults_SortPriceLowToHigh_OrdersByAscendingPrice()
    {
        var html = await GetHtmlAsync("/SearchResults?sort=PriceLowToHigh");

        // Id 17 ("Novelty Eyelash Yarn", $4.79) is the cheapest; Id 75 ("Candle Wick Pack", $5.06) is next.
        Assert.True(html.IndexOf("Novelty Eyelash Yarn") < html.IndexOf("Candle Wick Pack"));
    }

    [Fact]
    public async Task SearchResults_SortPriceHighToLow_OrdersByDescendingPrice()
    {
        var html = await GetHtmlAsync("/SearchResults?sort=PriceHighToLow");

        // Id 18 ("Fabric Marker Set", $78.68) is the priciest; Id 52 ("Chipboard Letter Set", $78.08) is next.
        Assert.True(html.IndexOf("Fabric Marker Set") < html.IndexOf("Chipboard Letter Set"));
    }

    [Fact]
    public async Task SearchResults_SortNameAToZ_OrdersAlphabetically()
    {
        var html = await GetHtmlAsync("/SearchResults?sort=NameAToZ");

        // "Acrylic Yarn Bundle" sorts first alphabetically across the whole catalog, "Artificial Succulent Pick" next.
        Assert.True(html.IndexOf("Acrylic Yarn Bundle") < html.IndexOf("Artificial Succulent Pick"));
    }

    [Fact]
    public async Task SearchResults_SortSelect_MarksTheActiveOptionSelected()
    {
        var html = await GetHtmlAsync("/SearchResults?sort=NameAToZ");

        Assert.Matches(new Regex(@"<option value=""NameAToZ""[^>]*selected", RegexOptions.IgnoreCase), html);
    }

    // Pagination tests (ticket #17): 24 results per page, against the unfiltered 100-Product catalog.

    [Fact]
    public async Task SearchResults_FirstPage_Shows24ProductsAndTheFullTotalCount()
    {
        var html = await GetHtmlAsync("/SearchResults");

        Assert.Equal(24, Regex.Matches(html, "product-card__name\">").Count);
        Assert.Contains("100 results", html);
    }

    [Fact]
    public async Task SearchResults_LastPage_ShowsOnlyThePartialRemainder()
    {
        // ceil(100 / 24) = 5 pages; the fifth holds the remaining 4 (indices 96-99 under the default Featured sort).
        var html = await GetHtmlAsync("/SearchResults?page=5");

        Assert.Equal(4, Regex.Matches(html, "product-card__name\">").Count);
        Assert.Contains("100 results", html); // TotalCount stays the full count, not the page size.
        Assert.Contains("Floral Pick Assortment - Deluxe", html); // id 100, confirmed on page 5 of the default sort
    }

    [Fact]
    public async Task SearchResults_PageNumberPastTheEnd_ShowsTheLastPageInsteadOfErroring()
    {
        var html = await GetHtmlAsync("/SearchResults?page=9999");

        Assert.Equal(4, Regex.Matches(html, "product-card__name\">").Count); // same as the real last page (5)
        Assert.Contains("100 results", html);
        Assert.Contains("Floral Pick Assortment - Deluxe", html);
    }

    [Fact]
    public async Task SearchResults_NonNumericPage_DoesNotErrorAndFallsBackToPageOne()
    {
        var html = await GetHtmlAsync("/SearchResults?page=not-a-number");

        // Model binding failure on a non-numeric int leaves Page at its default (1) rather than throwing.
        Assert.Equal(24, Regex.Matches(html, "product-card__name\">").Count);
        Assert.Contains("100 results", html);
    }

    [Fact]
    public async Task SearchResults_PageLinks_PreserveFiltersAndSortInTheQueryString()
    {
        // inStockOnly leaves ~90 Products - still enough for a second page - combined with an explicit sort.
        var html = await GetHtmlAsync("/SearchResults?inStockOnly=true&sort=PriceHighToLow");

        var pageTwoLink = Regex.Match(html, @"<a[^>]*search-results__page-link[^>]*href=""([^""]*page=2[^""]*)""");
        Assert.True(pageTwoLink.Success, "Expected a page-2 link in the rendered pager.");

        var href = pageTwoLink.Groups[1].Value;
        Assert.Contains("inStockOnly=true", href);
        Assert.Contains("sort=PriceHighToLow", href);
    }

    [Fact]
    public async Task SearchResults_FilterForm_OmitsAPageFieldSoSubmittingItResetsToPageOne()
    {
        var html = await GetHtmlAsync("/SearchResults?page=3");

        var formMatch = Regex.Match(html, @"<form class=""filters"".*?</form>", RegexOptions.Singleline);
        Assert.True(formMatch.Success, "Expected the filters form to be present.");
        Assert.DoesNotContain("name=\"page\"", formMatch.Value);
    }
}

using System.Net;
using System.Text.RegularExpressions;
using CraftStore.Web.Models;

namespace CraftStore.Tests;

/// <summary>
/// HTTP-level tests for the Landing Page (ticket #20): the home page's "Shop by category" grid, Featured Products
/// row, and chat-assistant invite tile. The hero itself predates this ticket and isn't re-tested here.
/// </summary>
public class LandingPageTests : IClassFixture<CraftStoreWebApplicationFactory>
{
    private readonly CraftStoreWebApplicationFactory _factory;

    public LandingPageTests(CraftStoreWebApplicationFactory factory) => _factory = factory;

    private async Task<string> GetHtmlAsync(string url)
    {
        var response = await _factory.CreateBrowser().GetAsync(url);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return WebUtility.HtmlDecode(await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Landing_ShowsAllTenCategoriesWithCoverImagesLinkingToTheirSearchResults()
    {
        var html = await GetHtmlAsync("/");

        // The standard catalog's ten Categories (see SeedData); every seeded Product gets 1-4 pictures, so every
        // Category's lowest-id Product has a Primary Image to use as its cover.
        string[] categoryNames =
        [
            "Paint", "Yarn", "Fabric", "Beads & Jewelry", "Drawing & Sketching",
            "Paper & Scrapbooking", "Sewing Notions", "Candle & Soap Making", "Woodcraft", "Floral & Garden"
        ];
        foreach (var name in categoryNames)
        {
            Assert.Contains(name, html);
        }

        Assert.Equal(10, Regex.Matches(html, "class=\"category-cover-card\"").Count);
        Assert.Equal(10, Regex.Matches(html, @"<img class=""category-cover-card__image"" src=""/media/product-images/[^""]+\.svg""").Count);
        Assert.Matches(new Regex(@"href=""/SearchResults\?categoryId=1""[^>]*>[\s\S]{0,400}?Paint"), html);
    }

    [Fact]
    public async Task Landing_CategoryWithNoProducts_ShowsThePlaceholderCoverTileInstead()
    {
        await _factory.SeedAsync(db =>
        {
            db.Categories.Add(new Category { Id = 9001, Name = "Empty Test Category" });
            return Task.CompletedTask;
        });

        var html = await GetHtmlAsync("/");

        // The shared top bar's category strip also lists every Category by name (no pictures), so search for this
        // Category's cover tile starting from the Landing Page's own "Shop by category" grid, not the top bar.
        var gridStart = html.IndexOf("category-grid", StringComparison.Ordinal);
        var cardStart = html.IndexOf("Empty Test Category", gridStart, StringComparison.Ordinal);
        Assert.True(cardStart >= 0, "Empty Test Category cover card not found in the category grid");
        // Bound the window to this Category's own <a>, not a neighboring cover card's picture in the same grid.
        var anchorStart = html.LastIndexOf("<a class=\"category-cover-card\"", cardStart, StringComparison.Ordinal);
        var cardHtml = html[anchorStart..cardStart];
        Assert.Contains("category-cover-card__image-placeholder", cardHtml);
        Assert.DoesNotContain("category-cover-card__image\"", cardHtml);
    }

    [Fact]
    public async Task Landing_ShowsOnlyFeaturedProductsLinkingToTheirDetailPage()
    {
        var html = await GetHtmlAsync("/");

        var featuredStart = html.IndexOf("Featured Products", StringComparison.Ordinal);
        Assert.True(featuredStart >= 0, "Featured Products section not found");
        var chatInviteStart = html.IndexOf("chat-invite", StringComparison.Ordinal);
        var featuredSection = html[featuredStart..chatInviteStart];

        // Featured ids/names from the standard catalog (see ProductCatalogSeeder's fixture data).
        Assert.Contains("Bamboo Yarn Skein", featuredSection);
        Assert.Contains("Sketchbook (9x12)", featuredSection);
        Assert.Matches(new Regex(@"href=""/Products/13""[^>]*>[\s\S]{0,400}?Bamboo Yarn Skein"), html);

        // Id 1, "Paint Brush Variety Pack", is not Featured, so must not appear in the Featured row.
        Assert.DoesNotContain("Paint Brush Variety Pack", featuredSection);
    }

    [Fact]
    public async Task Landing_FeaturedProductWithNoImages_ShowsThePlaceholderTileInstead()
    {
        const int productId = 9002;
        await _factory.SeedAsync(db =>
        {
            db.Products.Add(new Product
            {
                Id = productId,
                Name = "Picture-less Featured Product",
                Brand = "Test Brand",
                Description = "Seeded Featured with zero Product Images on purpose.",
                Price = 12.00m,
                CategoryId = 1,
                Aisle = "Aisle 9",
                StockQuantity = 5,
                Featured = true
            });
            return Task.CompletedTask;
        });

        var html = await GetHtmlAsync("/");

        Assert.Contains("Picture-less Featured Product", html);
        var cardStart = html.IndexOf("Picture-less Featured Product", StringComparison.Ordinal);
        var cardHtml = html[Math.Max(0, cardStart - 600)..cardStart];
        Assert.Contains("product-card__image-placeholder", cardHtml);
        Assert.DoesNotContain("product-card__image\"", cardHtml);
    }

    [Fact]
    public async Task Landing_ShowsTheChatAssistantInviteTile()
    {
        var html = await GetHtmlAsync("/");

        Assert.Contains("Not sure where to start?", html);
        Assert.Contains("ask our assistant where something is", html);
    }

    [Fact]
    public async Task Landing_HasNoInventedPromotionOrBestSellerContent()
    {
        var html = await GetHtmlAsync("/");

        Assert.DoesNotMatch(new Regex("sale|% off|deal of the|best.?seller|limited time|clearance", RegexOptions.IgnoreCase), html);
    }
}

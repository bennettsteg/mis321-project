using System.Text.RegularExpressions;
using CraftStore.Web.Models;

namespace CraftStore.Tests;

/// <summary>
/// Catalog card (ticket #14): Primary Image if present, else placeholder. Seeded Products all have pictures
/// (<see cref="ProductCatalogSeederTests"/>), so this seeds an imageless one.
/// </summary>
public class CatalogCardImageTests : IClassFixture<CraftStoreWebApplicationFactory>
{
    private readonly CraftStoreWebApplicationFactory _factory;

    public CatalogCardImageTests(CraftStoreWebApplicationFactory factory) => _factory = factory;

    private async Task<string> GetHtmlAsync(string url)
    {
        var response = await _factory.CreateBrowser().GetAsync(url);
        Assert.Equal(System.Net.HttpStatusCode.OK, response.StatusCode);
        return System.Net.WebUtility.HtmlDecode(await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Catalog_AProductWithAPrimaryImage_RendersItsImageUrl()
    {
        var html = await GetHtmlAsync("/SearchResults");

        // Every seeded standard-catalog Product gets 1-4 placeholder pictures with exactly one primary.
        Assert.Matches(new Regex(@"<img class=""product-card__image"" src=""/media/product-images/[^""]+\.svg"""), html);
    }

    [Fact]
    public async Task Catalog_AProductWithNoImages_ShowsThePlaceholderTileInstead()
    {
        const int productId = 9001;
        await _factory.SeedAsync(db =>
        {
            db.Products.Add(new Product
            {
                Id = productId,
                Name = "Picture-less Test Product",
                Brand = "Test Brand",
                Description = "Seeded with zero Product Images on purpose.",
                Price = 9.99m,
                CategoryId = 1,
                Aisle = "Aisle 9",
                StockQuantity = 5
            });
            return Task.CompletedTask;
        });

        // Searched by name to isolate it from catalog pagination (ticket #17, 24 per page).
        var html = await GetHtmlAsync("/SearchResults?searchText=Picture-less");

        Assert.Contains("Picture-less Test Product", html);
        var cardStart = html.IndexOf("Picture-less Test Product", StringComparison.Ordinal);
        var cardHtml = html[Math.Max(0, cardStart - 600)..cardStart];
        Assert.Contains("product-card__image-placeholder", cardHtml);
        Assert.DoesNotContain("product-card__image\"", cardHtml);
    }
}

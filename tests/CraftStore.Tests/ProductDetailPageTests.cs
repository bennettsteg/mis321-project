using System.Net;
using System.Text.RegularExpressions;
using CraftStore.Web.Models;

namespace CraftStore.Tests;

/// <summary>
/// HTTP-level tests for the Product Detail Page (ticket #19, GLOSSARY.md "Product Detail Page") at
/// <c>/Products/{id}</c>. Each test seeds its own Product (and, where needed, its own Product Images) so tests never
/// depend on the standard catalog's generated picture counts.
/// </summary>
public class ProductDetailPageTests : IClassFixture<CraftStoreWebApplicationFactory>
{
    private static int _nextProductId = 7000;
    private static int _nextCategoryId = 7500;

    private readonly CraftStoreWebApplicationFactory _factory;

    public ProductDetailPageTests(CraftStoreWebApplicationFactory factory) => _factory = factory;

    /// <summary>
    /// A fresh Category with no Products of its own, so a "More in this Category" assertion never has to compete
    /// with the standard catalog's generated Products (every one of SeedData's 10 Categories already has some).
    /// </summary>
    private async Task<int> SeedCategoryAsync(string name)
    {
        var id = Interlocked.Increment(ref _nextCategoryId);
        await _factory.SeedAsync(db =>
        {
            db.Categories.Add(new Category { Id = id, Name = name });
            return Task.CompletedTask;
        });
        return id;
    }

    private async Task<int> SeedProductAsync(
        string name, decimal price, int stock, string description, string brand, string aisle = "Aisle 7", int categoryId = 1)
    {
        var id = Interlocked.Increment(ref _nextProductId);
        await _factory.SeedAsync(db =>
        {
            db.Products.Add(new Product
            {
                Id = id,
                Name = name,
                Price = price,
                CategoryId = categoryId,
                Aisle = aisle,
                StockQuantity = stock,
                Description = description,
                Brand = brand
            });
            return Task.CompletedTask;
        });
        return id;
    }

    private Task SeedImageAsync(int productId, string storageKey, bool isPrimary, int sortOrder, string altText) =>
        _factory.SeedAsync(db =>
        {
            db.ProductImages.Add(new ProductImage
            {
                ProductId = productId,
                StorageKey = storageKey,
                IsPrimary = isPrimary,
                SortOrder = sortOrder,
                AltText = altText,
                Width = 600,
                Height = 600
            });
            return Task.CompletedTask;
        });

    private async Task<string> GetHtmlAsync(string url)
    {
        var response = await _factory.CreateBrowser().GetAsync(url);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return WebUtility.HtmlDecode(await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task ProductDetail_RendersNameBrandPriceAisleDescriptionAndBreadcrumb()
    {
        var id = await SeedProductAsync(
            "Detail Test Product", 23.45m, stock: 5,
            description: "A detailed description of the test product.", brand: "Test Brand", aisle: "Aisle 7", categoryId: 1);

        var html = await GetHtmlAsync($"/Products/{id}");

        Assert.Contains("Detail Test Product", html);
        Assert.Contains("Test Brand", html);
        Assert.Contains("$23.45", html);
        Assert.Contains("Aisle 7", html);
        Assert.Contains("A detailed description of the test product.", html);
        Assert.Contains("/SearchResults?categoryId=1", html);
        Assert.Contains("Paint", html); // Category 1's name (see SeedData.cs)
    }

    [Fact]
    public async Task ProductDetail_UnknownId_ReturnsNotFound()
    {
        var response = await _factory.CreateBrowser().GetAsync("/Products/99999999");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task ProductDetail_SinglePictureProduct_ShowsTheLargeImageButNoThumbnailStrip()
    {
        var id = await SeedProductAsync("Single Picture Product", 9.99m, stock: 5, description: "Has one picture.", brand: "Test Brand");
        await SeedImageAsync(id, "only.svg", isPrimary: true, sortOrder: 0, altText: "Single Picture Product");

        var html = await GetHtmlAsync($"/Products/{id}");

        Assert.Contains("/media/product-images/only.svg", html);
        Assert.DoesNotContain("product-gallery__thumbs", html);
        Assert.DoesNotContain("product-gallery__thumb\"", html);
    }

    [Fact]
    public async Task ProductDetail_MultiPictureProduct_ThumbnailLinksSwitchTheLargePictureWithoutJavaScript()
    {
        var id = await SeedProductAsync("Multi Picture Product", 14.99m, stock: 5, description: "Has three pictures.", brand: "Test Brand");
        await SeedImageAsync(id, "primary.svg", isPrimary: true, sortOrder: 0, altText: "Multi Picture Product - main");
        await SeedImageAsync(id, "second.svg", isPrimary: false, sortOrder: 0, altText: "Multi Picture Product - view 2");
        await SeedImageAsync(id, "third.svg", isPrimary: false, sortOrder: 1, altText: "Multi Picture Product - view 3");

        var defaultView = await GetHtmlAsync($"/Products/{id}");
        var secondView = await GetHtmlAsync($"/Products/{id}?image=1");

        // Default large picture is the Primary Image (gallery order: primary first, then SortOrder, then Id).
        Assert.Matches(new Regex(@"<img class=""product-gallery__image"" src=""/media/product-images/primary\.svg"""), defaultView);
        Assert.DoesNotContain("<img class=\"product-gallery__image\" src=\"/media/product-images/second.svg\"", defaultView);

        // A plain <a> link with ?image=1 switches the large picture to the second image in gallery order - no
        // JavaScript is involved (ADR 0005 allows JS only for the chat widget, present on every page regardless).
        Assert.Matches(new Regex(@"<img class=""product-gallery__image"" src=""/media/product-images/second\.svg"""), secondView);
        Assert.Matches(new Regex($@"<a[^>]*href=""/Products/{id}\?image=1"""), defaultView);

        // All three thumbnails are present and carry alt text.
        Assert.Contains("product-gallery__thumbs", defaultView);
        Assert.Contains("Multi Picture Product - view 2", defaultView);
        Assert.Contains("Multi Picture Product - view 3", defaultView);
    }

    [Fact]
    public async Task ProductDetail_OutOfStockProduct_AddToCartIsDisabledAndRelabeled()
    {
        var id = await SeedProductAsync("Out Of Stock Detail Product", 11.00m, stock: 0, description: "None left.", brand: "Test Brand");

        var html = await GetHtmlAsync($"/Products/{id}");

        Assert.Contains("Out of stock", html);
        Assert.Matches(new Regex(@"<button class=""buy-box__add-button"" type=""submit"" disabled[^>]*>\s*Out of stock\s*</button>"), html);
        Assert.Matches(new Regex(@"<input id=""buy-box-quantity""[^>]*disabled"), html);
    }

    [Fact]
    public async Task ProductDetail_InStockProduct_AddToCartAddsTheChosenQuantity()
    {
        var id = await SeedProductAsync("In Stock Detail Product", 5.00m, stock: 20, description: "Plenty left.", brand: "Test Brand");
        var client = _factory.CreateBrowser();

        var response = await client.SubmitFormAsync($"/Products/{id}", new Dictionary<string, string>
        {
            ["productId"] = id.ToString(),
            ["quantity"] = "4"
        }, "/Cart?handler=Add");
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);

        var cartResponse = await client.GetAsync("/Cart");
        var cartHtml = WebUtility.HtmlDecode(await cartResponse.Content.ReadAsStringAsync());

        Assert.Matches(new Regex($@"data-product-id=""{id}""\s+data-quantity=""4"""), cartHtml);
    }

    [Fact]
    public async Task ProductDetail_MoreInCategoryRow_ExcludesTheCurrentProductButIncludesSiblings()
    {
        var categoryId = await SeedCategoryAsync("More-In-Category Test Category");
        var id = await SeedProductAsync("More-In-Category Main Product", 10.00m, stock: 5, description: "The one being viewed.", brand: "Test Brand", categoryId: categoryId);
        var siblingId = await SeedProductAsync("More-In-Category Sibling Product", 12.00m, stock: 5, description: "A sibling in the same Category.", brand: "Test Brand", categoryId: categoryId);

        var html = await GetHtmlAsync($"/Products/{id}");

        Assert.Contains("More-In-Category Sibling Product", html);

        var sectionStart = html.IndexOf("more-in-category", StringComparison.Ordinal);
        Assert.True(sectionStart >= 0, "Expected a \"More in this Category\" section to render.");
        var sectionHtml = html[sectionStart..];
        Assert.DoesNotContain("More-In-Category Main Product", sectionHtml);
        Assert.Contains("More-In-Category Sibling Product", sectionHtml);
    }
}

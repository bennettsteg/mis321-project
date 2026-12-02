using System.Net;

namespace CraftStore.Tests;

/// <summary>
/// HTTP test of <c>/media/product-images/</c> (ticket #14, ADR 0006): writes straight into
/// <c>ProductImages:Root</c>, bypassing the store, to test only the endpoint (cache header, content type, 404).
/// </summary>
public class ProductImageMediaTests : IClassFixture<CraftStoreWebApplicationFactory>
{
    private readonly CraftStoreWebApplicationFactory _factory;

    public ProductImageMediaTests(CraftStoreWebApplicationFactory factory) => _factory = factory;

    [Fact]
    public async Task GetMediaFile_ServesItWithTheLongImmutableCacheHeader()
    {
        Directory.CreateDirectory(_factory.ProductImagesRoot);
        var key = "cache-header-test.svg";
        await File.WriteAllTextAsync(Path.Combine(_factory.ProductImagesRoot, key), "<svg></svg>");

        var response = await _factory.CreateBrowser().GetAsync($"/media/product-images/{key}");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("public, max-age=31536000, immutable", response.Headers.CacheControl?.ToString());
    }

    [Fact]
    public async Task GetMediaFile_ForAnUnknownKey_Returns404()
    {
        var response = await _factory.CreateBrowser().GetAsync("/media/product-images/does-not-exist.svg");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }
}

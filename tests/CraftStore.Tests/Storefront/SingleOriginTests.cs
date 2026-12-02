using System.Net;

namespace CraftStore.Tests;

/// <summary>
/// Storefront and Staff Portal share one origin (ADR 0005): boot needs only the connection string (no JWT secret or
/// frontend origin), with no CORS.
/// </summary>
public class SingleOriginTests : IClassFixture<CraftStoreWebApplicationFactory>
{
    private readonly CraftStoreWebApplicationFactory _factory;

    public SingleOriginTests(CraftStoreWebApplicationFactory factory) => _factory = factory;

    [Fact]
    public async Task Host_BootsWithOnlyTheConnectionString_AndServesTheCatalog()
    {
        var response = await _factory.CreateBrowser().GetAsync("/SearchResults");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task CrossOriginRequest_GetsNoCorsHeaders()
    {
        var request = new HttpRequestMessage(HttpMethod.Get, "/SearchResults");
        request.Headers.Add("Origin", "http://localhost:5500");

        var response = await _factory.CreateBrowser().SendAsync(request);

        Assert.False(response.Headers.Contains("Access-Control-Allow-Origin"));
    }
}

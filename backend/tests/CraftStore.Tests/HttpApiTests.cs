using System.Net;
using System.Net.Http.Json;
using CraftStore.Web.Contracts;
using CraftStore.Web.Contracts.Auth;
using CraftStore.Web.Models;

namespace CraftStore.Tests;

public class HttpApiTests : IClassFixture<CraftStoreWebApplicationFactory>
{
    private readonly CraftStoreWebApplicationFactory _factory;

    public HttpApiTests(CraftStoreWebApplicationFactory factory) => _factory = factory;

    [Fact]
    public async Task GetCategories_ReturnsSeededCategories()
    {
        var client = _factory.CreateClient();

        var response = await client.GetAsync("/api/products/categories");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var categories = await response.Content.ReadFromJsonAsync<List<CategoryDto>>();
        Assert.NotNull(categories);
        Assert.NotEmpty(categories);
    }

    [Fact]
    public async Task Login_WithSeededCustomer_ReturnsToken()
    {
        await _factory.SeedCustomerAsync("seeded-shopper@example.com", "pw-for-seeded-shopper");
        var client = _factory.CreateClient();

        var response = await client.PostAsJsonAsync(
            "/api/auth/login",
            new LoginRequest("seeded-shopper@example.com", "pw-for-seeded-shopper"));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<AuthResponseDto>();
        Assert.NotNull(body);
        Assert.False(string.IsNullOrEmpty(body.Token));
    }

    [Fact]
    public async Task StaffLogin_WithSeededManager_ReturnsToken()
    {
        await _factory.SeedStaffAsync("seeded-manager@example.com", "pw-for-seeded-manager", StaffRole.Manager);
        var client = _factory.CreateClient();

        var response = await client.PostAsJsonAsync(
            "/api/auth/staff/login",
            new LoginRequest("seeded-manager@example.com", "pw-for-seeded-manager"));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }
}

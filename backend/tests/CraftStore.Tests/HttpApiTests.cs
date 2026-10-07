using System.Net;
using System.Net.Http.Json;
using CraftStore.Web.Contracts.Auth;
using CraftStore.Web.Models;

namespace CraftStore.Tests;

public class HttpApiTests : IClassFixture<CraftStoreWebApplicationFactory>
{
    private readonly CraftStoreWebApplicationFactory _factory;

    public HttpApiTests(CraftStoreWebApplicationFactory factory) => _factory = factory;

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

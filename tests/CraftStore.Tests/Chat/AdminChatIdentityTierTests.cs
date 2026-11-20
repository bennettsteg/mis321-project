using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using CraftStore.Web.Services.Chat;

namespace CraftStore.Tests;

/// <summary>
/// Identity-tier resolution and reachability for the Staff Portal chat endpoint (<c>/api/admin/chat</c>, issue
/// #43): only a Staff cookie can ever reach it (Cashier or Manager tier, resolved from the already-authenticated
/// principal - never Guest or Customer), an unsafe POST needs the same antiforgery token as every other
/// <c>/api/admin</c> endpoint (see <c>StaffAccessTests</c>), and a Customer cookie or anonymous caller is
/// rejected before the action ever runs. Mirrors <see cref="ChatIdentityTierTests"/>'s pattern against the same
/// <see cref="ChatRecordingWebApplicationFactory"/>, whose <see cref="ChatRecordingWebApplicationFactory.StaffPortalChat"/>
/// records this endpoint's resolved tier independently of the Storefront endpoint's.
/// </summary>
public class AdminChatIdentityTierTests : IClassFixture<ChatRecordingWebApplicationFactory>
{
    private readonly ChatRecordingWebApplicationFactory _factory;

    public AdminChatIdentityTierTests(ChatRecordingWebApplicationFactory factory) => _factory = factory;

    private static async Task<string> GetAntiforgeryTokenAsync(HttpClient client)
    {
        var me = await client.GetFromJsonAsync<JsonElement>("/api/admin/me");
        return me.GetProperty("antiforgeryToken").GetString()!;
    }

    private static async Task<HttpResponseMessage> PostChatAsync(HttpClient client, string token, object? body = null)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, "/api/admin/chat")
        {
            Content = JsonContent.Create(body ?? new { message = "how many do we have in stock?" })
        };
        request.Headers.Add(Web.Controllers.Admin.AdminApiController.AntiforgeryHeaderName, token);
        return await client.SendAsync(request);
    }

    private async Task<IdentityTier> AskAsync(HttpClient client)
    {
        var token = await GetAntiforgeryTokenAsync(client);
        var before = _factory.StaffPortalChat.Tiers.Count;
        var response = await PostChatAsync(client, token);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(before + 1, _factory.StaffPortalChat.Tiers.Count);
        return _factory.StaffPortalChat.Tiers[^1];
    }

    [Fact]
    public async Task SignedInCashier_IsResolvedAsCashier()
    {
        var client = _factory.CreateBrowser();
        await client.LoginStaffAsync(StaffAuthTests.SeededCashierEmail, StaffAuthTests.SeededCashierPassword);

        Assert.Equal(IdentityTier.Cashier, await AskAsync(client));
    }

    [Fact]
    public async Task SignedInManager_IsResolvedAsManager()
    {
        var client = _factory.CreateBrowser();
        await client.LoginStaffAsync(StaffAuthTests.SeededManagerEmail, StaffAuthTests.SeededManagerPassword);

        Assert.Equal(IdentityTier.Manager, await AskAsync(client));
    }

    [Fact]
    public async Task Anonymous_IsRejectedBeforeReachingTheEndpoint()
    {
        var response = await _factory.CreateBrowser().PostAsync("/api/admin/chat", JsonContent.Create(new { message = "hi" }));

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task CustomerCookie_CannotReachTheStaffPortalChatEndpoint()
    {
        await _factory.SeedCustomerAsync("customer-at-staff-chat@example.com", "pw-for-customer-at-staff-chat");
        var client = _factory.CreateBrowser();
        await client.LoginCustomerAsync("customer-at-staff-chat@example.com", "pw-for-customer-at-staff-chat");

        var response = await client.PostAsync("/api/admin/chat", JsonContent.Create(new { message = "hi" }));

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task UnsafePost_WithoutTheAntiforgeryToken_IsRejected()
    {
        var client = _factory.CreateBrowser();
        await client.LoginStaffAsync(StaffAuthTests.SeededCashierEmail, StaffAuthTests.SeededCashierPassword);
        await client.GetAsync("/api/admin/me"); // issues the antiforgery cookie, token deliberately not sent back

        var response = await client.PostAsync("/api/admin/chat", JsonContent.Create(new { message = "hi" }));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task ClientSuppliedTier_IsIgnored()
    {
        var client = _factory.CreateBrowser();
        await client.LoginStaffAsync(StaffAuthTests.SeededCashierEmail, StaffAuthTests.SeededCashierPassword);
        var token = await GetAntiforgeryTokenAsync(client);

        var before = _factory.StaffPortalChat.Tiers.Count;
        var response = await PostChatAsync(client, token, new { message = "hi", tier = "Manager", identityTier = "Manager" });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(before + 1, _factory.StaffPortalChat.Tiers.Count);

        // Still Cashier, not the client-supplied "Manager" - tier comes only from the authenticated Staff role.
        Assert.Equal(IdentityTier.Cashier, _factory.StaffPortalChat.Tiers[^1]);
    }
}

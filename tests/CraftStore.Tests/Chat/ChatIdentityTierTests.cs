using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using CraftStore.Web.Services.Chat;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using CraftStore.Web.Services.Chat.Providers;

namespace CraftStore.Tests;

/// <summary>
/// Records the identity tier an orchestration instance resolved, in place of calling a model. Implements both
/// per-endpoint marker interfaces (issue #43) purely so one class can stand in for either endpoint's instance -
/// each test registers its own separate instance per marker, so the two endpoints' recordings never mix.
/// </summary>
public class RecordingChatOrchestrationService : IStorefrontChatOrchestrationService, IStaffPortalChatOrchestrationService
{
    public List<IdentityTier> Tiers { get; } = [];
    public List<int?> CustomerIds { get; } = [];

    public Task<string> GetReplyAsync(IdentityTier tier, string userMessage, IReadOnlyList<ChatMessage> history, CancellationToken cancellationToken = default, int? customerId = null)
    {
        Tiers.Add(tier);
        CustomerIds.Add(customerId);
        return Task.FromResult("recorded");
    }
}

/// <summary>Replaces both chat endpoints' real orchestration instances with independent recording fakes.</summary>
public class ChatRecordingWebApplicationFactory : CraftStoreWebApplicationFactory
{
    public RecordingChatOrchestrationService StorefrontChat { get; } = new();
    public RecordingChatOrchestrationService StaffPortalChat { get; } = new();

    protected override void ConfigureTestServices(IServiceCollection services)
    {
        services.Replace(ServiceDescriptor.Singleton<IStorefrontChatOrchestrationService>(StorefrontChat));
        services.Replace(ServiceDescriptor.Singleton<IStaffPortalChatOrchestrationService>(StaffPortalChat));
    }
}

/// <summary>
/// Identity-tier resolution for the Storefront chat endpoint (<c>/api/chat</c>) - issue #43: this endpoint never
/// authenticates against the Staff scheme at all, so it only ever resolves Guest or Customer, regardless of
/// whether the caller also holds a Staff cookie. The Staff Portal endpoint's own tier resolution
/// (Cashier/Manager only) is covered separately in <see cref="AdminChatIdentityTierTests"/>.
/// </summary>
public class ChatIdentityTierTests : IClassFixture<ChatRecordingWebApplicationFactory>
{
    private readonly ChatRecordingWebApplicationFactory _factory;

    public ChatIdentityTierTests(ChatRecordingWebApplicationFactory factory) => _factory = factory;

    private async Task<IdentityTier> AskAsync(HttpClient client, object? body = null, Action<HttpRequestMessage>? tweak = null)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, "/api/chat")
        {
            Content = JsonContent.Create(body ?? new { message = "where is the paint?" })
        };
        tweak?.Invoke(request);

        var before = _factory.StorefrontChat.Tiers.Count;
        var response = await client.SendAsync(request);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(before + 1, _factory.StorefrontChat.Tiers.Count);
        return _factory.StorefrontChat.Tiers[^1];
    }

    [Fact]
    public async Task AnonymousVisitor_IsAGuest()
    {
        Assert.Equal(IdentityTier.Guest, await AskAsync(_factory.CreateBrowser()));
    }

    [Fact]
    public async Task LoggedInCustomer_IsResolvedFromTheCookieAsCustomer()
    {
        await _factory.SeedCustomerAsync("chat-customer@example.com", "pw-for-chat-customer");
        var client = _factory.CreateBrowser();
        await client.LoginCustomerAsync("chat-customer@example.com", "pw-for-chat-customer");

        Assert.Equal(IdentityTier.Customer, await AskAsync(client));
    }

    [Fact]
    public async Task ClientSuppliedTier_IsIgnored()
    {
        var tier = await AskAsync(
            _factory.CreateBrowser(),
            body: new { message = "hi", tier = "Manager", identityTier = "Manager" },
            tweak: r =>
            {
                r.Headers.Add("X-Identity-Tier", "Manager");
                r.Headers.Add("Cookie", "tier=Manager; craftstore:tier=Staff");
            });

        Assert.Equal(IdentityTier.Guest, tier);
    }

    [Fact]
    public async Task SignedInManager_WithNoCustomerCookie_IsResolvedAsGuest()
    {
        // Issue #43: the Storefront endpoint never consults the Staff scheme at all, so a Staff cookie alone -
        // Manager or Cashier - carries no weight here. The Staff Portal endpoint is the only way to reach the
        // Manager tier (see AdminChatIdentityTierTests).
        var client = _factory.CreateBrowser();
        await client.LoginStaffAsync(StaffAuthTests.SeededManagerEmail, StaffAuthTests.SeededManagerPassword);

        Assert.Equal(IdentityTier.Guest, await AskAsync(client));
    }

    [Fact]
    public async Task SignedInCashier_WithNoCustomerCookie_IsResolvedAsGuest()
    {
        var client = _factory.CreateBrowser();
        await client.LoginStaffAsync(StaffAuthTests.SeededCashierEmail, StaffAuthTests.SeededCashierPassword);

        Assert.Equal(IdentityTier.Guest, await AskAsync(client));
    }

    [Fact]
    public async Task StaffCookieAlone_IsDistinctFromASignedInCustomer()
    {
        await _factory.SeedCustomerAsync("cashier-is-not-customer@example.com", "pw-for-cashier-is-not-customer");
        var customerClient = _factory.CreateBrowser();
        await customerClient.LoginCustomerAsync("cashier-is-not-customer@example.com", "pw-for-cashier-is-not-customer");

        var cashierClient = _factory.CreateBrowser();
        await cashierClient.LoginStaffAsync(StaffAuthTests.SeededCashierEmail, StaffAuthTests.SeededCashierPassword);

        Assert.Equal(IdentityTier.Customer, await AskAsync(customerClient));
        Assert.Equal(IdentityTier.Guest, await AskAsync(cashierClient));
    }

    [Fact]
    public async Task StaffMemberWhoAlsoHoldsACustomerCookie_IsResolvedAsCustomer()
    {
        // Since this endpoint ignores the Staff scheme entirely, holding a Customer cookie is the only thing
        // that matters here, even for someone who is also signed in as Staff elsewhere.
        await _factory.SeedCustomerAsync("manager-who-shops@example.com", "pw-for-manager-who-shops");
        var client = _factory.CreateBrowser();
        await client.LoginCustomerAsync("manager-who-shops@example.com", "pw-for-manager-who-shops");
        await client.LoginStaffAsync(StaffAuthTests.SeededManagerEmail, StaffAuthTests.SeededManagerPassword);

        Assert.Equal(IdentityTier.Customer, await AskAsync(client));
    }

    [Fact]
    public async Task SignedOutManager_FallsBackToGuest()
    {
        var client = _factory.CreateBrowser();
        await client.LoginStaffAsync(StaffAuthTests.SeededManagerEmail, StaffAuthTests.SeededManagerPassword);
        await client.SubmitFormAsync("/admin/login", new Dictionary<string, string>(), postUrl: "/admin/logout");

        Assert.Equal(IdentityTier.Guest, await AskAsync(client));
    }

    [Fact]
    public async Task BearerTokenInTheAuthorizationHeader_IsIgnored()
    {
        var tier = await AskAsync(_factory.CreateBrowser(),
            tweak: r => r.Headers.Authorization = new AuthenticationHeaderValue("Bearer", "any-token-at-all"));

        Assert.Equal(IdentityTier.Guest, tier);
    }
}

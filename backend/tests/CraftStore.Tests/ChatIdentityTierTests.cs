using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using CraftStore.Web.Contracts.Auth;
using CraftStore.Web.Models;
using CraftStore.Web.Services.Chat;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace CraftStore.Tests;

/// <summary>Records the identity tier /api/chat resolved, in place of calling a model.</summary>
public class RecordingChatOrchestrationService : IChatOrchestrationService
{
    public List<IdentityTier> Tiers { get; } = [];

    public Task<string> GetReplyAsync(IdentityTier tier, string userMessage, IReadOnlyList<ChatMessage> history, CancellationToken cancellationToken = default)
    {
        Tiers.Add(tier);
        return Task.FromResult("recorded");
    }
}

public class ChatRecordingWebApplicationFactory : CraftStoreWebApplicationFactory
{
    public RecordingChatOrchestrationService Chat { get; } = new();

    protected override void ConfigureTestServices(IServiceCollection services) =>
        services.Replace(ServiceDescriptor.Singleton<IChatOrchestrationService>(Chat));
}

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

        var before = _factory.Chat.Tiers.Count;
        var response = await client.SendAsync(request);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(before + 1, _factory.Chat.Tiers.Count);
        return _factory.Chat.Tiers[^1];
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
    public async Task StaffManagerBearerToken_StillResolvesAsManagerUntilTheStaffCookieReplacesIt()
    {
        await _factory.SeedStaffAsync("chat-manager@example.com", "pw-for-chat-manager", StaffRole.Manager);
        var client = _factory.CreateBrowser();
        var login = await client.PostAsJsonAsync("/api/auth/staff/login", new LoginRequest("chat-manager@example.com", "pw-for-chat-manager"));
        var token = (await login.Content.ReadFromJsonAsync<AuthResponseDto>())!.Token;

        var tier = await AskAsync(client, tweak: r => r.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token));

        Assert.Equal(IdentityTier.Manager, tier);
    }
}

using System.Net;
using CraftStore.Web.Services.Auth;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.Extensions.DependencyInjection;

namespace CraftStore.Tests;

/// <summary>A clock tests can move forward; wired into the Staff cookie handler by <see cref="ClockedWebApplicationFactory"/>.</summary>
public class TestClock : TimeProvider
{
    private DateTimeOffset _now = new(2026, 10, 7, 9, 0, 0, TimeSpan.Zero);

    public override DateTimeOffset GetUtcNow() => _now;

    public void Advance(TimeSpan by) => _now += by;
}

public class ClockedWebApplicationFactory : CraftStoreWebApplicationFactory
{
    public TestClock Clock { get; } = new();

    protected override void ConfigureTestServices(IServiceCollection services) =>
        services.PostConfigure<CookieAuthenticationOptions>(StaffAuth.Scheme, options => options.TimeProvider = Clock);
}

/// <summary>The Staff session lapses after 60 minutes without activity, and never lives past 10 hours from sign-in.</summary>
public class StaffSessionLifetimeTests : IClassFixture<ClockedWebApplicationFactory>
{
    private readonly ClockedWebApplicationFactory _factory;

    public StaffSessionLifetimeTests(ClockedWebApplicationFactory factory) => _factory = factory;

    private async Task<HttpClient> SignedInManagerAsync()
    {
        var client = _factory.CreateBrowser();
        await client.LoginStaffAsync(StaffAuthTests.SeededManagerEmail, StaffAuthTests.SeededManagerPassword);
        return client;
    }

    private static async Task<HttpStatusCode> MeStatusAsync(HttpClient client) =>
        (await client.GetAsync("/api/admin/me")).StatusCode;

    [Fact]
    public async Task Session_IsStillValidJustUnderAnHourOfInactivity()
    {
        var client = await SignedInManagerAsync();

        _factory.Clock.Advance(TimeSpan.FromMinutes(59));

        Assert.Equal(HttpStatusCode.OK, await MeStatusAsync(client));
    }

    [Fact]
    public async Task Session_LapsesAfterAnHourOfInactivity()
    {
        var client = await SignedInManagerAsync();

        _factory.Clock.Advance(TimeSpan.FromMinutes(61));

        Assert.Equal(HttpStatusCode.Unauthorized, await MeStatusAsync(client));
    }

    [Fact]
    public async Task Activity_SlidesTheInactivityWindow()
    {
        var client = await SignedInManagerAsync();

        _factory.Clock.Advance(TimeSpan.FromMinutes(40));
        Assert.Equal(HttpStatusCode.OK, await MeStatusAsync(client));

        // 80 minutes after sign-in, but only 40 since the last request.
        _factory.Clock.Advance(TimeSpan.FromMinutes(40));
        Assert.Equal(HttpStatusCode.OK, await MeStatusAsync(client));
    }

    [Fact]
    public async Task ConstantActivity_StillEndsTenHoursAfterSignIn()
    {
        var client = await SignedInManagerAsync();

        // Active every 30 minutes for 9.5 hours: every request succeeds.
        for (var elapsed = 30; elapsed <= 9 * 60 + 30; elapsed += 30)
        {
            _factory.Clock.Advance(TimeSpan.FromMinutes(30));
            Assert.Equal(HttpStatusCode.OK, await MeStatusAsync(client));
        }

        _factory.Clock.Advance(TimeSpan.FromMinutes(31));
        Assert.Equal(HttpStatusCode.Unauthorized, await MeStatusAsync(client));
    }
}

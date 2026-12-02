using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.AspNetCore.Routing.Patterns;
using Microsoft.Extensions.DependencyInjection;

namespace CraftStore.Tests;

/// <summary>
/// Fails whenever a Staff API endpoint is added without a deliberate policy. To add an endpoint under /api/admin,
/// add it to <see cref="ExpectedPolicies"/> with the policy it must carry.
/// </summary>
public class AdminAuthorizationGuardTests : IClassFixture<CraftStoreWebApplicationFactory>
{
    /// <summary>The explicit expected-policy map. Includes the test-only endpoints from <see cref="AdminTestController"/>.</summary>
    private static readonly Dictionary<string, ExpectedAccess> ExpectedPolicies = new()
    {
        ["GET /api/admin/me"] = ExpectedAccess.StaffOnly,
        ["GET /api/admin/test-support/staff"] = ExpectedAccess.StaffOnly,
        ["GET /api/admin/test-support/manager"] = ExpectedAccess.ManagerOnly,
        ["POST /api/admin/test-support/change"] = ExpectedAccess.StaffOnly,
        ["POST /api/admin/logout"] = ExpectedAccess.StaffOnly,
        ["POST /api/admin/lookup/customer"] = ExpectedAccess.StaffOnly,
        ["POST /api/admin/lookup/order"] = ExpectedAccess.StaffOnly,
        ["GET /api/admin/products"] = ExpectedAccess.ManagerOnly,
        ["PUT /api/admin/products/{id:int}"] = ExpectedAccess.ManagerOnly,
        ["POST /api/admin/products/{productId:int}/reorders"] = ExpectedAccess.ManagerOnly,
        ["POST /api/admin/reorders/{reorderId:int}/receive"] = ExpectedAccess.ManagerOnly,
        ["POST /api/admin/reorders/{reorderId:int}/cancel"] = ExpectedAccess.ManagerOnly,
        ["GET /api/admin/reports/kpis"] = ExpectedAccess.ManagerOnly,
        ["GET /api/admin/reports/sales"] = ExpectedAccess.ManagerOnly,
        ["GET /api/admin/reports/inventory"] = ExpectedAccess.ManagerOnly,
        ["GET /api/admin/reports/filters"] = ExpectedAccess.ManagerOnly,
        ["GET /api/admin/reports/inventory/export"] = ExpectedAccess.ManagerOnly,
        // Issue #43: the Staff Portal chat endpoint - Cashier and Manager both reach it (Inventory is gated
        // inside the chat tool set itself, not at the controller/policy level), so it carries the same
        // StaffOnly policy as every other Staff-Portal-wide endpoint, not ManagerOnly.
        ["POST /api/admin/chat"] = ExpectedAccess.StaffOnly
    };

    private readonly CraftStoreWebApplicationFactory _factory;

    public AdminAuthorizationGuardTests(CraftStoreWebApplicationFactory factory) => _factory = factory;

    [Fact]
    public void EveryStaffApiEndpoint_CarriesExactlyItsExpectedPolicy()
    {
        var endpoints = _factory.Services.GetRequiredService<EndpointDataSource>().Endpoints;

        var problems = AdminEndpointGuard.Check(endpoints, ExpectedPolicies);

        Assert.True(problems.Count == 0, string.Join(Environment.NewLine, problems));
    }

    // The checker itself: each case feeds it a synthetic endpoint set containing one violation.

    private static RouteEndpoint Endpoint(string pattern, string method, params object[] metadata)
    {
        var builder = new RouteEndpointBuilder(_ => Task.CompletedTask, RoutePatternFactory.Parse(pattern), 0);
        builder.Metadata.Add(new HttpMethodMetadata([method]));
        foreach (var item in metadata)
            builder.Metadata.Add(item);
        return (RouteEndpoint)builder.Build();
    }

    private static readonly Dictionary<string, ExpectedAccess> OneStaffEndpoint = new()
    {
        ["GET /api/admin/things"] = ExpectedAccess.StaffOnly
    };

    [Fact]
    public void Checker_AcceptsEndpointsThatMatchTheMap()
    {
        var endpoints = new[]
        {
            Endpoint("api/admin/things", "GET", new AuthorizeAttribute("StaffOnly")),
            Endpoint("api/admin/secrets", "GET", new AuthorizeAttribute("StaffOnly"), new AuthorizeAttribute("ManagerOnly")),
            Endpoint("api/admin/ping", "GET", new AllowAnonymousAttribute()),
            Endpoint("api/chat", "POST") // outside /api/admin: ignored
        };
        var expected = new Dictionary<string, ExpectedAccess>
        {
            ["GET /api/admin/things"] = ExpectedAccess.StaffOnly,
            ["GET /api/admin/secrets"] = ExpectedAccess.ManagerOnly,
            ["GET /api/admin/ping"] = ExpectedAccess.Anonymous
        };

        Assert.Empty(AdminEndpointGuard.Check(endpoints, expected));
    }

    [Fact]
    public void Checker_FailsOnAnEndpointMissingFromTheMap()
    {
        var endpoints = new[]
        {
            Endpoint("api/admin/things", "GET", new AuthorizeAttribute("StaffOnly")),
            Endpoint("api/admin/forgotten", "DELETE", new AuthorizeAttribute("StaffOnly"))
        };

        var problems = AdminEndpointGuard.Check(endpoints, OneStaffEndpoint);

        Assert.Contains(problems, p => p.StartsWith("DELETE /api/admin/forgotten") && p.Contains("not listed"));
    }

    [Fact]
    public void Checker_FailsOnAPlainAuthorizeWithNoPolicy()
    {
        var endpoints = new[] { Endpoint("api/admin/things", "GET", new AuthorizeAttribute()) };

        var problems = AdminEndpointGuard.Check(endpoints, OneStaffEndpoint);

        Assert.Contains(problems, p => p.Contains("without a named policy"));
    }

    [Fact]
    public void Checker_FailsOnAPlainAuthorizeAddedBesideTheStaffOnlyPolicy()
    {
        var endpoints = new[] { Endpoint("api/admin/things", "GET", new AuthorizeAttribute("StaffOnly"), new AuthorizeAttribute()) };

        Assert.NotEmpty(AdminEndpointGuard.Check(endpoints, OneStaffEndpoint));
    }

    [Fact]
    public void Checker_FailsOnARolesOnlyAuthorize()
    {
        var endpoints = new[] { Endpoint("api/admin/things", "GET", new AuthorizeAttribute { Roles = "Manager" }) };

        Assert.NotEmpty(AdminEndpointGuard.Check(endpoints, OneStaffEndpoint));
    }

    [Fact]
    public void Checker_FailsOnAnEndpointWithNoAuthorizationAtAll()
    {
        var endpoints = new[] { Endpoint("api/admin/things", "GET") };

        var problems = AdminEndpointGuard.Check(endpoints, OneStaffEndpoint);

        Assert.Contains(problems, p => p.Contains("no authorization metadata"));
    }

    [Fact]
    public void Checker_FailsWhenTheEndpointIsWeakerThanTheMapSays()
    {
        var endpoints = new[] { Endpoint("api/admin/things", "GET", new AuthorizeAttribute("StaffOnly")) };
        var expected = new Dictionary<string, ExpectedAccess> { ["GET /api/admin/things"] = ExpectedAccess.ManagerOnly };

        var problems = AdminEndpointGuard.Check(endpoints, expected);

        Assert.Contains(problems, p => p.Contains("expected ManagerOnly") && p.Contains("StaffOnly"));
    }

    [Fact]
    public void Checker_FailsWhenAnEndpointIsAnonymousButTheMapSaysStaffOnly()
    {
        var endpoints = new[] { Endpoint("api/admin/things", "GET", new AuthorizeAttribute("StaffOnly"), new AllowAnonymousAttribute()) };

        Assert.NotEmpty(AdminEndpointGuard.Check(endpoints, OneStaffEndpoint));
    }

    [Fact]
    public void Checker_FailsOnAnUnrecognisedPolicy()
    {
        var endpoints = new[] { Endpoint("api/admin/things", "GET", new AuthorizeAttribute("SomethingElse")) };

        var problems = AdminEndpointGuard.Check(endpoints, OneStaffEndpoint);

        Assert.Contains(problems, p => p.Contains("unrecognised") && p.Contains("SomethingElse"));
    }

    [Fact]
    public void Checker_FailsOnAMapEntryWithNoMatchingEndpoint()
    {
        var problems = AdminEndpointGuard.Check([], OneStaffEndpoint);

        Assert.Contains(problems, p => p.Contains("no such endpoint exists"));
    }

    [Fact]
    public void Checker_MatchesThePrefixCaseInsensitivelyAndIgnoresLookalikes()
    {
        var endpoints = new[]
        {
            Endpoint("/API/Admin/things", "GET"),
            Endpoint("api/administrators", "GET")
        };

        var problems = AdminEndpointGuard.Check(endpoints, new Dictionary<string, ExpectedAccess>());

        Assert.Single(problems);
        Assert.Contains("/API/Admin/things", problems[0]);
    }
}

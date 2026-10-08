using CraftStore.Web.Services.Auth;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace CraftStore.Tests;

public enum ExpectedAccess
{
    StaffOnly,
    ManagerOnly,
    Anonymous
}

/// <summary>
/// The comparison behind the authorization guard test: every <c>/api/admin/*</c> endpoint must be listed in an explicit
/// expected-policy map and must carry exactly that named policy. Returns human-readable problems; empty means the
/// endpoints and the map agree. Separate from the test that feeds it the real host's endpoints so the checker itself
/// can be shown to catch violations.
/// </summary>
public static class AdminEndpointGuard
{
    private const string Prefix = "api/admin";

    public static IReadOnlyList<string> Check(
        IEnumerable<Endpoint> endpoints,
        IReadOnlyDictionary<string, ExpectedAccess> expected)
    {
        var problems = new List<string>();
        var seen = new HashSet<string>();

        foreach (var endpoint in endpoints.OfType<RouteEndpoint>().Where(IsAdminApi))
        {
            var key = KeyOf(endpoint);
            seen.Add(key);

            if (!expected.TryGetValue(key, out var expectedAccess))
            {
                problems.Add($"{key}: not listed in the expected-policy map; add it with its deliberate policy.");
                continue;
            }

            var (actual, error) = Classify(endpoint);
            if (error is not null)
                problems.Add($"{key}: {error}");
            else if (actual != expectedAccess)
                problems.Add($"{key}: expected {expectedAccess} but the endpoint is {actual}.");
        }

        problems.AddRange(expected.Keys
            .Where(key => !seen.Contains(key))
            .Select(key => $"{key}: listed in the expected-policy map but no such endpoint exists."));

        return problems;
    }

    public static string KeyOf(RouteEndpoint endpoint)
    {
        var methods = (endpoint.Metadata.GetMetadata<HttpMethodMetadata>()?.HttpMethods ?? ["ANY"]).Order();
        return $"{string.Join(",", methods)} /{endpoint.RoutePattern.RawText?.TrimStart('/')}";
    }

    private static bool IsAdminApi(RouteEndpoint endpoint)
    {
        var path = endpoint.RoutePattern.RawText?.TrimStart('/') ?? "";
        return path.Equals(Prefix, StringComparison.OrdinalIgnoreCase)
            || path.StartsWith(Prefix + "/", StringComparison.OrdinalIgnoreCase);
    }

    private static (ExpectedAccess? Access, string? Error) Classify(Endpoint endpoint)
    {
        var authorize = endpoint.Metadata.GetOrderedMetadata<IAuthorizeData>();

        if (authorize.Any(a => string.IsNullOrWhiteSpace(a.Policy)))
            return (null, "has an [Authorize] without a named policy; name StaffOnly or ManagerOnly explicitly.");

        var unknown = authorize.Select(a => a.Policy!).Except([StaffAuth.StaffOnlyPolicy, StaffAuth.ManagerOnlyPolicy]).ToList();
        if (unknown.Count > 0)
            return (null, $"uses unrecognised polic{(unknown.Count == 1 ? "y" : "ies")} {string.Join(", ", unknown)}.");

        if (endpoint.Metadata.GetMetadata<IAllowAnonymous>() is not null)
            return (ExpectedAccess.Anonymous, null);

        if (authorize.Any(a => a.Policy == StaffAuth.ManagerOnlyPolicy))
            return (ExpectedAccess.ManagerOnly, null);

        if (authorize.Any(a => a.Policy == StaffAuth.StaffOnlyPolicy))
            return (ExpectedAccess.StaffOnly, null);

        return (null, "has no authorization metadata at all.");
    }
}

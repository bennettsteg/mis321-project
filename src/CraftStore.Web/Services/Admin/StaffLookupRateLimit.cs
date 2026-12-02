using System.Security.Claims;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.RateLimiting;

namespace CraftStore.Web.Services.Admin;

/// <summary>
/// Rate limit on Users page lookups: <see cref="PermitLimit"/> per Staff member per <see cref="Window"/>, shared by
/// Customer and Order Lookup. Plenty at the counter, far too slow to guess codes or emails. Excess gets an immediate
/// 429 (no queue).
/// <para>
/// Partitioned by Staff id, so <c>app.UseRateLimiter()</c> must follow <c>UseAuthorization()</c>: StaffOnly puts the
/// principal on <c>HttpContext.User</c>, and anonymous calls get 401 before counting.
/// </para>
/// </summary>
public static class StaffLookupRateLimit
{
    public const string PolicyName = "StaffLookup";
    public const int PermitLimit = 20;
    public static readonly TimeSpan Window = TimeSpan.FromMinutes(1);

    public static void Configure(RateLimiterOptions options)
    {
        options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
        options.AddPolicy(PolicyName, context => RateLimitPartition.GetFixedWindowLimiter(
            "staff:" + (context.User.FindFirstValue(ClaimTypes.NameIdentifier)
                ?? context.Connection.RemoteIpAddress?.ToString()
                ?? "unknown"),
            _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = PermitLimit,
                Window = Window,
                QueueLimit = 0
            }));
    }
}

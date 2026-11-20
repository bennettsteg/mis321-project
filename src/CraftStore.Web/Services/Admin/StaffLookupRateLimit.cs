using System.Security.Claims;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.RateLimiting;

namespace CraftStore.Web.Services.Admin;

/// <summary>
/// The rate limit on the Users page lookups: <see cref="PermitLimit"/> lookups per Staff member per
/// <see cref="Window"/>, shared across Customer and Order Lookup. Generous for a person helping at the counter, far
/// too slow to guess Order Confirmation Codes or emails. Extra requests get 429 immediately (no queueing).
/// <para>
/// Partitioned by the Staff member's id. <c>app.UseRateLimiter()</c> must come after <c>UseAuthorization()</c>: the
/// Staff principal is only on <c>HttpContext.User</c> once the StaffOnly policy has authenticated it, and anonymous
/// calls are then already turned away with 401 before they count.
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

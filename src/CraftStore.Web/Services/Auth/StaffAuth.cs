using System.Globalization;
using System.Security.Claims;
using CraftStore.Web.Models;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.Options;

namespace CraftStore.Web.Services.Auth;

/// <summary>
/// The Staff cookie authentication scheme and the authorization policies bound to it. Kept entirely separate from
/// <see cref="CustomerAuth"/>: its own cookie, its own login page, and policies that authenticate against this
/// scheme only, so a Customer cookie can never satisfy them.
/// </summary>
public static class StaffAuth
{
    public const string Scheme = "Staff";
    public const string CookieName = "CraftStore.Staff";
    public const string LoginPath = "/admin/login";
    public const string PortalPath = "/admin/";

    /// <summary>Cashier or Manager.</summary>
    public const string StaffOnlyPolicy = "StaffOnly";

    /// <summary>Manager only.</summary>
    public const string ManagerOnlyPolicy = "ManagerOnly";

    /// <summary>Inactivity limit: the cookie is renewed on activity and lapses after this long without any.</summary>
    public static readonly TimeSpan SlidingLifetime = TimeSpan.FromMinutes(60);

    /// <summary>Hard limit from sign-in (one shift), however active the session is.</summary>
    public static readonly TimeSpan AbsoluteLifetime = TimeSpan.FromHours(10);

    private const string AbsoluteExpiryItem = "craftstore:absolute-expiry";

    public static void ConfigureCookie(CookieAuthenticationOptions options)
    {
        options.Cookie.Name = CookieName;
        options.Cookie.HttpOnly = true;
        options.Cookie.SecurePolicy = CookieSecurePolicy.Always;    // Will only send over HTTPS
        options.Cookie.SameSite = SameSiteMode.Strict;              // Will not allow sends from other sites (CSRF)
        options.ExpireTimeSpan = SlidingLifetime;
        options.SlidingExpiration = true;
        options.LoginPath = LoginPath;
        options.AccessDeniedPath = LoginPath;

        // API paths answer with status codes; only page requests are redirected to the login page.
        options.Events.OnRedirectToLogin = context => CookieRedirects.RedirectOrStatus(context, StatusCodes.Status401Unauthorized);
        options.Events.OnRedirectToAccessDenied = context => CookieRedirects.RedirectOrStatus(context, StatusCodes.Status403Forbidden);
        options.Events.OnValidatePrincipal = EnforceAbsoluteLifetimeAsync;
    }

    public static void ConfigureAuthorization(AuthorizationOptions options)
    {
        options.AddPolicy(StaffOnlyPolicy, policy => policy
            .AddAuthenticationSchemes(Scheme)
            .RequireAuthenticatedUser()
            .RequireRole(nameof(StaffRole.Cashier), nameof(StaffRole.Manager)));

        options.AddPolicy(ManagerOnlyPolicy, policy => policy
            .AddAuthenticationSchemes(Scheme)
            .RequireAuthenticatedUser()
            .RequireRole(nameof(StaffRole.Manager)));
    }

    public static Task SignInAsync(HttpContext httpContext, Staff staff) // Creates the staff cookie
    {
        var identity = new ClaimsIdentity(  // builds the claim using staff ID, emial, role and tier
        [
            new Claim(ClaimTypes.NameIdentifier, staff.Id.ToString()),
            new Claim(ClaimTypes.Email, staff.Email),
            new Claim(ClaimTypes.Role, staff.Role.ToString()),
            new Claim(ChatIdentityClaims.Tier, ChatIdentityClaims.TierStaff)
        ], Scheme);

        // The same clock the cookie handler uses, so the absolute limit and the sliding window agree.
        var options = httpContext.RequestServices.GetRequiredService<IOptionsMonitor<CookieAuthenticationOptions>>().Get(Scheme);
        var now = (options.TimeProvider ?? TimeProvider.System).GetUtcNow();

        // A session cookie (not persistent): closing the browser on a shared terminal ends the session.
        var properties = new AuthenticationProperties { IsPersistent = false };
        properties.Items[AbsoluteExpiryItem] = (now + AbsoluteLifetime).ToString("O", CultureInfo.InvariantCulture);

        return httpContext.SignInAsync(Scheme, new ClaimsPrincipal(identity), properties);
    }

    public static Task SignOutAsync(HttpContext httpContext) => httpContext.SignOutAsync(Scheme);

    /// <summary>Sliding renewal alone would let an active session live forever, so the sign-in time bounds it.</summary>
    private static async Task EnforceAbsoluteLifetimeAsync(CookieValidatePrincipalContext context)
    {
        var timeProvider = context.Options.TimeProvider ?? TimeProvider.System;

        DateTimeOffset? expiresAt = context.Properties.Items.TryGetValue(AbsoluteExpiryItem, out var raw)
            && DateTimeOffset.TryParse(raw, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var parsed)
                ? parsed
                : null;

        if (expiresAt is null || timeProvider.GetUtcNow() >= expiresAt)
        {
            context.RejectPrincipal();
            await context.HttpContext.SignOutAsync(Scheme);
        }
    }
}

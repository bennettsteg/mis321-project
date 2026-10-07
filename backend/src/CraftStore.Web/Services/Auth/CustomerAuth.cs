using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using CraftStore.Web.Models;

namespace CraftStore.Web.Services.Auth;

/// <summary>The Customer cookie authentication scheme: name, cookie settings and principal construction.</summary>
public static class CustomerAuth
{
    public const string Scheme = "Customer";
    public const string CookieName = "CraftStore.Customer";
    public const string LoginPath = "/Account/Login";
    public static readonly TimeSpan Lifetime = TimeSpan.FromDays(14);

    public static void ConfigureCookie(CookieAuthenticationOptions options)
    {
        options.Cookie.Name = CookieName;
        options.Cookie.HttpOnly = true;
        options.Cookie.SecurePolicy = CookieSecurePolicy.Always;
        options.Cookie.SameSite = SameSiteMode.Lax;
        options.ExpireTimeSpan = Lifetime;
        options.SlidingExpiration = true;
        options.LoginPath = LoginPath;
        options.AccessDeniedPath = LoginPath;

        // API paths answer with status codes; only page requests are redirected to the login page.
        options.Events.OnRedirectToLogin = context => RedirectOrStatus(context, StatusCodes.Status401Unauthorized);
        options.Events.OnRedirectToAccessDenied = context => RedirectOrStatus(context, StatusCodes.Status403Forbidden);
    }

    public static Task SignInAsync(HttpContext httpContext, Customer customer)
    {
        var identity = new ClaimsIdentity(
        [
            new Claim(ClaimTypes.NameIdentifier, customer.Id.ToString()),
            new Claim(ClaimTypes.Email, customer.Email),
            new Claim(ChatIdentityClaims.Tier, ChatIdentityClaims.TierCustomer)
        ], Scheme);

        return httpContext.SignInAsync(
            Scheme,
            new ClaimsPrincipal(identity),
            new AuthenticationProperties { IsPersistent = true });
    }

    public static Task SignOutAsync(HttpContext httpContext) => httpContext.SignOutAsync(Scheme);

    internal static Task RedirectOrStatus(RedirectContext<CookieAuthenticationOptions> context, int statusCode)
    {
        if (context.Request.Path.StartsWithSegments("/api"))
            context.Response.StatusCode = statusCode;
        else
            context.Response.Redirect(context.RedirectUri);

        return Task.CompletedTask;
    }
}

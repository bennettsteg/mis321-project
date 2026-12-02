using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;

namespace CraftStore.Web.Services.Auth;

/// <summary>Cookie-scheme redirect behavior shared by the Customer and Staff schemes.</summary>
internal static class CookieRedirects
{
    /// <summary>API paths get a status code; page requests redirect to the scheme's login or denied page.</summary>
    public static Task RedirectOrStatus(RedirectContext<CookieAuthenticationOptions> context, int statusCode)
    {
        if (context.Request.Path.StartsWithSegments("/api"))
            context.Response.StatusCode = statusCode;
        else
            context.Response.Redirect(context.RedirectUri);

        return Task.CompletedTask;
    }
}

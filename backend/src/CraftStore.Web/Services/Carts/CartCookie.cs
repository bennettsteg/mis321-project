using System.Security.Claims;
using System.Security.Cryptography;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.WebUtilities;

namespace CraftStore.Web.Services.Carts;

/// <summary>
/// The Guest's cart-token cookie: an opaque random value (never a database id) that is HttpOnly, Secure, SameSite=Lax
/// and lives 30 days from the last Cart write, matching how long the server keeps an idle Guest Cart.
/// </summary>
public static partial class CartCookie
{
    public const string Name = "CraftStore.Cart";

    private const int TokenBytes = 32;

    [GeneratedRegex("^[A-Za-z0-9_-]{43}$")]
    private static partial Regex TokenShape();

    /// <summary>The Cart owner for this request: the signed-in Customer, otherwise the Guest named by a well-formed cookie.</summary>
    public static CartOwner OwnerOf(HttpContext httpContext)
    {
        var customerId = httpContext.User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (httpContext.User.Identity?.IsAuthenticated == true && int.TryParse(customerId, out var id))
            return CartOwner.Customer(id);

        return CartOwner.Guest(ReadToken(httpContext.Request));
    }

    /// <summary>The Guest's token if the cookie is present and well-formed, else null (garbage is ignored, never trusted).</summary>
    public static string? ReadToken(HttpRequest request) =>
        request.Cookies.TryGetValue(Name, out var value) && value is not null && TokenShape().IsMatch(value) ? value : null;

    /// <summary>
    /// The owner for a write, and the cookie's 30 days restart. A Guest keeps a cookie token only if it names a Cart
    /// the server created; any other token (absent, or well-formed but planted by someone else) is replaced by a
    /// fresh server-generated one, so an attacker cannot choose the token a victim's Cart will live under.
    /// </summary>
    public static async Task<CartOwner> OwnerForWriteAsync(HttpContext httpContext, ICartService cartService)
    {
        var owner = OwnerOf(httpContext);
        if (owner.CustomerId is not null)
            return owner;

        var token = owner.GuestToken is { } presented && await cartService.GuestCartExistsAsync(presented)
            ? presented
            : WebEncoders.Base64UrlEncode(RandomNumberGenerator.GetBytes(TokenBytes));
        httpContext.Response.Cookies.Append(Name, token, Options());
        return CartOwner.Guest(token);
    }

    /// <summary>
    /// Call right after a Customer signs in: folds the Guest Cart named by the cookie into the Customer's Cart
    /// and retires the cookie, so the Cart follows the account from here on.
    /// </summary>
    public static async Task MergeGuestCartIntoCustomerAsync(HttpContext httpContext, ICartService cartService, int customerId)
    {
        var token = ReadToken(httpContext.Request);
        if (token is not null)
            await cartService.MergeGuestCartAsync(token, customerId);

        if (httpContext.Request.Cookies.ContainsKey(Name))
            Clear(httpContext);
    }

    public static void Clear(HttpContext httpContext) =>
        httpContext.Response.Cookies.Delete(Name, Options());

    private static CookieOptions Options() => new()
    {
        HttpOnly = true,
        Secure = true,
        SameSite = SameSiteMode.Lax,
        Expires = DateTimeOffset.UtcNow.Add(CartService.GuestCartLifetime),
        IsEssential = true
    };
}

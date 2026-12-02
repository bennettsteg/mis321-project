using System.Security.Claims;
using System.Security.Cryptography;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.WebUtilities;

namespace CraftStore.Web.Services.Carts;

/// <summary>
/// Guest cart-token cookie: opaque random value (never a database id), HttpOnly, Secure, SameSite=Lax, lasting 30
/// days from the last Cart write, like the server's idle Guest Cart.
/// </summary>
public static partial class CartCookie
{
    public const string Name = "CraftStore.Cart";

    private const int TokenBytes = 32;

    [GeneratedRegex("^[A-Za-z0-9_-]{43}$")]
    private static partial Regex TokenShape();

    /// <summary>This request's Cart owner: the signed-in Customer, else the Guest in a well-formed cookie.</summary>
    public static CartOwner OwnerOf(HttpContext httpContext)
    {
        var customerId = httpContext.User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (httpContext.User.Identity?.IsAuthenticated == true && int.TryParse(customerId, out var id))
            return CartOwner.Customer(id);

        return CartOwner.Guest(ReadToken(httpContext.Request));
    }

    /// <summary>The Guest token if the cookie is well-formed, else null.</summary>
    public static string? ReadToken(HttpRequest request) =>
        request.Cookies.TryGetValue(Name, out var value) && value is not null && TokenShape().IsMatch(value) ? value : null;

    /// <summary>
    /// Owner for a write; restarts the 30 days. A Guest's token is kept only if it names a server-created Cart,
    /// otherwise replaced, so an attacker can't plant a token for a victim's Cart.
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
    /// Call after Customer sign-in: merges the cookie's Guest Cart into the Customer's and retires the cookie.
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

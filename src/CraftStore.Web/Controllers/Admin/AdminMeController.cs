using System.Security.Claims;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Mvc;

namespace CraftStore.Web.Controllers.Admin;

/// <summary>The signed-in Staff member's identity for the Staff Portal shell, plus the CSRF token for its later calls.</summary>
public class AdminMeController(IAntiforgery antiforgery) : AdminApiController
{
    public record MeResponse(string Email, string Role, string AntiforgeryToken);

    [HttpGet("me")]
    public ActionResult<MeResponse> Get()
    {
        var tokens = antiforgery.GetAndStoreTokens(HttpContext);
        return new MeResponse(
            User.FindFirstValue(ClaimTypes.Email)!,
            User.FindFirstValue(ClaimTypes.Role)!,
            tokens.RequestToken!);
    }
}

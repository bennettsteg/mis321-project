using CraftStore.Web.Services.Auth;
using Microsoft.AspNetCore.Mvc;

namespace CraftStore.Web.Controllers.Admin;

/// <summary>
/// JSON sign-out for the Staff Portal SPA, counterpart of the <c>/admin/logout</c> page. The SPA holds the API
/// antiforgery token from <c>GET /api/admin/me</c> (issued to the Staff principal), which that page's anonymous form
/// token flow can't use.
/// </summary>
public class AdminLogoutController : AdminApiController
{
    [HttpPost("logout")]
    public async Task<IActionResult> Logout()
    {
        await StaffAuth.SignOutAsync(HttpContext);
        return NoContent();
    }
}

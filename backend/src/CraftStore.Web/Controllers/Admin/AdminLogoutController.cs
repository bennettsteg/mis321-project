using CraftStore.Web.Services.Auth;
using Microsoft.AspNetCore.Mvc;

namespace CraftStore.Web.Controllers.Admin;

/// <summary>
/// Sign-out for the Staff Portal SPA. A JSON counterpart of the <c>/admin/logout</c> page: the SPA already holds the
/// API antiforgery token from <c>GET /api/admin/me</c>, which the page's form-token flow cannot use (that token is
/// issued to an anonymous page request, this one to the signed-in Staff principal).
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

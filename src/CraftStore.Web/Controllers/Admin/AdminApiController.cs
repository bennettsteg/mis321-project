using CraftStore.Web.Services.Auth;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CraftStore.Web.Controllers.Admin;

/// <summary>
/// Base for every Staff Portal JSON endpoint: the <c>/api/admin</c> route prefix, the <c>StaffOnly</c> policy and
/// antiforgery validation of unsafe requests (token sent in <see cref="AntiforgeryHeaderName"/>, issued by <c>GET /api/admin/me</c>).
/// Stricter endpoints add <c>[Authorize(Policy = StaffAuth.ManagerOnlyPolicy)]</c>. Every endpoint under this prefix
/// must be listed in the authorization guard test's expected-policy map.
/// </summary>
[ApiController]
[Route("api/admin")]
[Authorize(Policy = StaffAuth.StaffOnlyPolicy)]
[AutoValidateAntiforgeryToken]
public abstract class AdminApiController : ControllerBase
{
    public const string AntiforgeryHeaderName = "X-CSRF-TOKEN";
}

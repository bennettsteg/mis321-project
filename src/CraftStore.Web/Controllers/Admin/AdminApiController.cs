using CraftStore.Web.Services.Auth;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CraftStore.Web.Controllers.Admin;

/// <summary>
/// Base for Staff Portal JSON endpoints: <c>/api/admin</c> prefix, <c>StaffOnly</c> policy and antiforgery
/// validation of unsafe requests (token in <see cref="AntiforgeryHeaderName"/>, issued by <c>GET /api/admin/me</c>).
/// Stricter endpoints add <c>[Authorize(Policy = StaffAuth.ManagerOnlyPolicy)]</c>. Every endpoint here must be
/// listed in the authorization guard test's expected-policy map.
/// </summary>
[ApiController]
[Route("api/admin")]
[Authorize(Policy = StaffAuth.StaffOnlyPolicy)]
[AutoValidateAntiforgeryToken]
public abstract class AdminApiController : ControllerBase
{
    public const string AntiforgeryHeaderName = "X-CSRF-TOKEN";
}

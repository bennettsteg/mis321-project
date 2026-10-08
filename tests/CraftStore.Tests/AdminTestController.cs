using CraftStore.Web.Controllers.Admin;
using CraftStore.Web.Services.Auth;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CraftStore.Tests;

/// <summary>
/// Test-only endpoints that stand in for future Staff Portal APIs, so the shared base's behavior (StaffOnly,
/// antiforgery) and a stricter ManagerOnly endpoint can be observed without adding production surface.
/// Registered into the host by <see cref="CraftStoreWebApplicationFactory"/>.
/// </summary>
public class AdminTestController : AdminApiController
{
    [HttpGet("test-support/staff")]
    public IActionResult ReadAsStaff() => Ok(new { ok = true });

    [HttpGet("test-support/manager")]
    [Authorize(Policy = StaffAuth.ManagerOnlyPolicy)]
    public IActionResult ReadAsManager() => Ok(new { ok = true });

    [HttpPost("test-support/change")]
    public IActionResult ChangeSomething() => Ok(new { changed = true });
}

/// <summary>Test-only browser page behind the Staff policy (the real gated pages arrive with the Staff Portal).</summary>
[Route("test-support/staff-page")]
[Authorize(Policy = StaffAuth.StaffOnlyPolicy)]
public class StaffPageTestController : Controller
{
    [HttpGet]
    public IActionResult Get() => Content("staff page");
}

using CraftStore.Web.Controllers.Admin;
using CraftStore.Web.Services.Auth;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CraftStore.Tests;

/// <summary>
/// Test-only stand-ins for Staff APIs, to observe the base behavior (StaffOnly, antiforgery) and ManagerOnly without
/// production surface. Registered by <see cref="CraftStoreWebApplicationFactory"/>.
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

/// <summary>Test-only page behind the Staff policy.</summary>
[Route("test-support/staff-page")]
[Authorize(Policy = StaffAuth.StaffOnlyPolicy)]
public class StaffPageTestController : Controller
{
    [HttpGet]
    public IActionResult Get() => Content("staff page");
}

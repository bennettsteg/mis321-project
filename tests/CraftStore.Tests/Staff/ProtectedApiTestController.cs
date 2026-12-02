using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CraftStore.Tests;

/// <summary>
/// Test-only endpoint requiring default-scheme auth, to observe unauthenticated /api responses. Registered by
/// <see cref="CraftStoreWebApplicationFactory"/>.
/// </summary>
[ApiController]
[Route("api/test-support/protected")]
[Authorize]
public class ProtectedApiTestController : ControllerBase
{
    [HttpGet]
    public IActionResult Get() => Ok(new { email = User.Identity?.Name });
}

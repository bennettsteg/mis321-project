using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CraftStore.Tests;

/// <summary>
/// Test-only endpoint that requires authentication under the default scheme, so tests can observe how an
/// unauthenticated /api call is answered. Registered into the host by <see cref="CraftStoreWebApplicationFactory"/>.
/// </summary>
[ApiController]
[Route("api/test-support/protected")]
[Authorize]
public class ProtectedApiTestController : ControllerBase
{
    [HttpGet]
    public IActionResult Get() => Ok(new { email = User.Identity?.Name });
}

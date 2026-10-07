using CraftStore.Web.Contracts.Auth;
using CraftStore.Web.Services.Auth;
using Microsoft.AspNetCore.Mvc;

namespace CraftStore.Web.Controllers;

[ApiController]
[Route("api/auth")]
public class AuthController(IAuthService authService) : ControllerBase
{
    [HttpPost("staff/login")]
    public async Task<ActionResult<AuthResponseDto>> StaffLogin(LoginRequest request)
    {
        var result = await authService.LoginStaffAsync(request.Email, request.Password);
        return result.Success ? Ok(result.Response) : Unauthorized(new { message = result.ErrorMessage });
    }
}

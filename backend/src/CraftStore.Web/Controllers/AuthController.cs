using CraftStore.Web.Contracts.Auth;
using CraftStore.Web.Services.Auth;
using Microsoft.AspNetCore.Mvc;

namespace CraftStore.Web.Controllers;

[ApiController]
[Route("api/auth")]
public class AuthController(IAuthService authService) : ControllerBase
{
    [HttpPost("register")]
    public async Task<ActionResult<AuthResponseDto>> Register(RegisterCustomerRequest request)
    {
        var result = await authService.RegisterCustomerAsync(request.Email, request.Password);
        return result.Success ? Ok(result.Response) : Conflict(new { message = result.ErrorMessage });
    }

    [HttpPost("login")]
    public async Task<ActionResult<AuthResponseDto>> Login(LoginRequest request)
    {
        var result = await authService.LoginCustomerAsync(request.Email, request.Password);
        return result.Success ? Ok(result.Response) : Unauthorized(new { message = result.ErrorMessage });
    }

    [HttpPost("staff/login")]
    public async Task<ActionResult<AuthResponseDto>> StaffLogin(LoginRequest request)
    {
        var result = await authService.LoginStaffAsync(request.Email, request.Password);
        return result.Success ? Ok(result.Response) : Unauthorized(new { message = result.ErrorMessage });
    }
}

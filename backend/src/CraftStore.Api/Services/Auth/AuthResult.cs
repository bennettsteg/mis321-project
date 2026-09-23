using CraftStore.Api.Contracts.Auth;

namespace CraftStore.Api.Services.Auth;

public record AuthResult(bool Success, string? ErrorMessage, AuthResponseDto? Response)
{
    public static AuthResult Ok(AuthResponseDto response) => new(true, null, response);
    public static AuthResult Fail(string errorMessage) => new(false, errorMessage, null);
}

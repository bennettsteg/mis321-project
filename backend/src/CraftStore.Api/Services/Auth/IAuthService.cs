namespace CraftStore.Api.Services.Auth;

public interface IAuthService
{
    Task<AuthResult> RegisterCustomerAsync(string email, string password);
    Task<AuthResult> LoginCustomerAsync(string email, string password);
    Task<AuthResult> LoginStaffAsync(string email, string password);
}

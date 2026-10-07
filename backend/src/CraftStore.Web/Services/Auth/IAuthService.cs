namespace CraftStore.Web.Services.Auth;

public interface IAuthService
{
    Task<CustomerAuthResult> RegisterCustomerAsync(string email, string password);
    Task<CustomerAuthResult> LoginCustomerAsync(string email, string password);
    Task<AuthResult> LoginStaffAsync(string email, string password);
}

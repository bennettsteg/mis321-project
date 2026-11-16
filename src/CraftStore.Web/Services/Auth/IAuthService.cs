namespace CraftStore.Web.Services.Auth;

public interface IAuthService
{
    Task<CustomerAuthResult> RegisterCustomerAsync(string name, string email, string password);
    Task<CustomerAuthResult> LoginCustomerAsync(string email, string password);
    Task<StaffAuthResult> LoginStaffAsync(string email, string password);
}

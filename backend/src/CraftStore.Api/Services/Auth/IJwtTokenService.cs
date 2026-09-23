using CraftStore.Api.Models;

namespace CraftStore.Api.Services.Auth;

public interface IJwtTokenService
{
    string CreateCustomerToken(Customer customer);
    string CreateStaffToken(Staff staff);
}

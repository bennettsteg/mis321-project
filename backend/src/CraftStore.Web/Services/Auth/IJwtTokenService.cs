using CraftStore.Web.Models;

namespace CraftStore.Web.Services.Auth;

public interface IJwtTokenService
{
    string CreateCustomerToken(Customer customer);
    string CreateStaffToken(Staff staff);
}

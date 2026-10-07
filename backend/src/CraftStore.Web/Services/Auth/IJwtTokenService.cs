using CraftStore.Web.Models;

namespace CraftStore.Web.Services.Auth;

public interface IJwtTokenService
{
    string CreateStaffToken(Staff staff);
}

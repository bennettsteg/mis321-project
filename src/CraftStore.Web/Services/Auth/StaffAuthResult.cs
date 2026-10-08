using CraftStore.Web.Models;

namespace CraftStore.Web.Services.Auth;

public record StaffAuthResult(bool Success, string? ErrorMessage, Staff? Staff)
{
    public static StaffAuthResult Ok(Staff staff) => new(true, null, staff);
    public static StaffAuthResult Fail(string errorMessage) => new(false, errorMessage, null);
}

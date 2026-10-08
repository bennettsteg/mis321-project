using CraftStore.Web.Models;

namespace CraftStore.Web.Services.Auth;

public record CustomerAuthResult(bool Success, string? ErrorMessage, Customer? Customer)
{
    public static CustomerAuthResult Ok(Customer customer) => new(true, null, customer);
    public static CustomerAuthResult Fail(string errorMessage) => new(false, errorMessage, null);
}

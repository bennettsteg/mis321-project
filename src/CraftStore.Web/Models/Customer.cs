namespace CraftStore.Web.Models;

public class Customer
{
    public int Id { get; set; }

    /// <summary>
    /// The name shown in the storefront top bar after login, instead of the email. Required at registration; rows
    /// created before this existed hold "" and the top bar falls back to their email.
    /// </summary>
    public required string Name { get; set; }
    public required string Email { get; set; }
    public required string PasswordHash { get; set; }
}

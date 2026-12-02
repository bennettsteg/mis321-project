namespace CraftStore.Web.Models;

public class Customer
{
    public int Id { get; set; }

    /// <summary>
    /// Shown in the storefront top bar instead of email. Required at registration; older rows hold "" and fall back
    /// to email.
    /// </summary>
    public required string Name { get; set; }
    public required string Email { get; set; }
    public required string PasswordHash { get; set; }
}

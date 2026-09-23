namespace CraftStore.Api.Models;

public class Staff
{
    public int Id { get; set; }
    public required string Email { get; set; }
    public required string PasswordHash { get; set; }
    public StaffRole Role { get; set; }
}

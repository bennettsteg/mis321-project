namespace CraftStore.Web.Models;

/// <summary>
/// A Cart belongs to exactly one owner: a Customer (<see cref="CustomerId"/>) or a Guest identified by the opaque
/// <see cref="GuestToken"/> held in an HttpOnly cookie. See GLOSSARY.md (Cart, Guest).
/// </summary>
public class Cart
{
    public int Id { get; set; }

    public int? CustomerId { get; set; }
    public Customer? Customer { get; set; }

    /// <summary>Random, unguessable cookie value. Null for a Customer's Cart.</summary>
    public string? GuestToken { get; set; }

    /// <summary>Last write to this Cart; a Guest Cart idle for 30 days is stale and removed lazily.</summary>
    public DateTime LastActivityUtc { get; set; }

    public List<CartItem> Items { get; set; } = [];
}

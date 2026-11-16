namespace CraftStore.Web.Models;

/// <summary>
/// A completed purchase, online or in person (ADR 0002). Orders are never deleted. The contact details and line prices
/// are copies taken at purchase, so later account or Price edits do not rewrite history.
/// </summary>
public class Order
{
    public int Id { get; set; }

    /// <summary>Random, upper-case, unique; the sole lookup key for a Guest's Order (see <c>OrderConfirmationCode</c>).</summary>
    public required string ConfirmationCode { get; set; }

    public OrderChannel Channel { get; set; }
    public OrderStatus Status { get; set; } = OrderStatus.Placed;

    /// <summary>The Customer who placed it; null for a Guest's Order.</summary>
    public int? CustomerId { get; set; }
    public Customer? Customer { get; set; }

    public required string ContactName { get; set; }
    public required string ContactEmail { get; set; }

    public decimal Total { get; set; }
    public DateTime PlacedUtc { get; set; }

    public List<OrderLine> Lines { get; set; } = [];
}

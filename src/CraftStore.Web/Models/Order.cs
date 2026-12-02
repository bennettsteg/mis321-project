namespace CraftStore.Web.Models;

/// <summary>
/// A completed purchase from Checkout (later also POS), distinguished by <see cref="Channel"/>. Unlike a Cart, it
/// copies amounts, line names and prices at purchase, so later changes never alter it. See GLOSSARY.md (Order).
/// </summary>
public class Order
{
    public int Id { get; set; }

    /// <summary>
    /// Random shopper-facing code; the only lookup key for a Guest's Order. See GLOSSARY.md (Order Confirmation
    /// Code).
    /// </summary>
    public required string ConfirmationCode { get; set; }

    public OrderChannel Channel { get; set; }
    public OrderStatus Status { get; set; }
    public DateTime PlacedAtUtc { get; set; }

    /// <summary>The Customer who placed it, or null for a Guest Order.</summary>
    public int? CustomerId { get; set; }
    public Customer? Customer { get; set; }

    public required string ContactEmail { get; set; }

    public required string ShipName { get; set; }
    public required string ShipAddressLine1 { get; set; }
    public string? ShipAddressLine2 { get; set; }
    public required string ShipCity { get; set; }
    public required string ShipState { get; set; }
    public required string ShipPostalCode { get; set; }

    /// <summary>Last four digits of the demo card, for display only. No other card data is ever stored.</summary>
    public required string PaymentCardLast4 { get; set; }

    public decimal Subtotal { get; set; }
    public decimal ShippingFee { get; set; }
    public decimal Tax { get; set; }
    public decimal Total { get; set; }

    public List<OrderItem> Items { get; set; } = [];
}

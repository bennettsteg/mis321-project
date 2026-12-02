using CraftStore.Web.Models;

namespace CraftStore.Web.Services.Orders;

/// <summary>
/// An Order on the Orders &amp; Returns page. Like <see cref="OrderConfirmationView"/> it omits street address, ZIP
/// and email, since a Guest sees it with just the code. Amounts are as saved.
/// </summary>
public record OrderSummary(
    string ConfirmationCode,
    DateTime PlacedAtUtc,
    OrderStatus Status,
    IReadOnlyList<OrderConfirmationLine> Lines,
    decimal Total,
    OrderChannel Channel = OrderChannel.Online);

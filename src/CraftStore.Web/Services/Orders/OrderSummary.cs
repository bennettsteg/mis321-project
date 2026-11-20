using CraftStore.Web.Models;

namespace CraftStore.Web.Services.Orders;

/// <summary>
/// One Order as the Orders &amp; Returns page lists it: enough to recognise it and see where it stands. Like
/// <see cref="OrderConfirmationView"/> it leaves out the street address, ZIP code and email, because a Guest sees
/// one of these just by knowing the Order Confirmation Code. Amounts are the ones saved on the Order.
/// </summary>
public record OrderSummary(
    string ConfirmationCode,
    DateTime PlacedAtUtc,
    OrderStatus Status,
    IReadOnlyList<OrderConfirmationLine> Lines,
    decimal Total,
    OrderChannel Channel = OrderChannel.Online);

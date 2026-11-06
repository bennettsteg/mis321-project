namespace CraftStore.Web.Services.Orders;

/// <summary>
/// What the confirmation page may show about an Order. Anyone holding the Order Confirmation Code can open that
/// page, so this deliberately leaves out the street address, ZIP code and email: only the ship-to name and city.
/// Amounts are the ones saved on the Order, never recalculated.
/// </summary>
public record OrderConfirmationView(
    string ConfirmationCode,
    DateTime PlacedAtUtc,
    string ShipName,
    string ShipCity,
    string PaymentCardLast4,
    IReadOnlyList<OrderConfirmationLine> Lines,
    OrderTotals Totals);

public record OrderConfirmationLine(string ProductName, decimal UnitPrice, int Quantity, decimal LineTotal);

namespace CraftStore.Web.Services.Orders;

/// <summary>
/// What the confirmation page may show. Anyone with the code can open it, so no street address, ZIP or email, only
/// ship-to name and city. Amounts are as saved, never recalculated.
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

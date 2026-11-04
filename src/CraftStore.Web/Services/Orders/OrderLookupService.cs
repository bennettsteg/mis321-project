using CraftStore.Web.Data;
using Microsoft.EntityFrameworkCore;

namespace CraftStore.Web.Services.Orders;

public class OrderLookupService(CraftStoreDbContext db) : IOrderLookupService
{
    public async Task<OrderConfirmationView?> FindByConfirmationCodeAsync(string? code)
    {
        var normalized = code?.Trim().ToUpperInvariant();
        if (!OrderConfirmationCode.HasValidShape(normalized))
            return null;   // never query the database with junk

        // Select only the columns the page may show: the street address, ZIP and email are never even loaded.
        var order = await db.Orders
            .Where(o => o.ConfirmationCode == normalized)
            .Select(o => new
            {
                o.ConfirmationCode, o.PlacedAtUtc, o.ShipName, o.ShipCity, o.PaymentCardLast4,
                o.Subtotal, o.ShippingFee, o.Tax, o.Total,
                Lines = o.Items.OrderBy(i => i.Id)
                    .Select(i => new OrderConfirmationLine(i.ProductName, i.UnitPrice, i.Quantity, i.LineTotal))
                    .ToList()
            })
            .SingleOrDefaultAsync();

        return order is null
            ? null
            : new OrderConfirmationView(
                order.ConfirmationCode, order.PlacedAtUtc, order.ShipName, order.ShipCity, order.PaymentCardLast4,
                order.Lines,
                new OrderTotals(order.Subtotal, order.ShippingFee, order.Tax, order.Total));
    }
}

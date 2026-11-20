using CraftStore.Web.Data;
using CraftStore.Web.Models;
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

    public async Task<OrderSummary?> FindSummaryByConfirmationCodeAsync(string? code)
    {
        var normalized = code?.Trim().ToUpperInvariant();
        if (!OrderConfirmationCode.HasValidShape(normalized))
            return null;   // never query the database with junk

        var rows = await SummaryRows(db.Orders.Where(o => o.ConfirmationCode == normalized)).ToListAsync();
        return rows.Select(ToSummary).SingleOrDefault();
    }

    public async Task<IReadOnlyList<OrderSummary>> GetOrdersForCustomerAsync(int customerId)
    {
        var rows = await SummaryRows(db.Orders
                .Where(o => o.CustomerId == customerId)
                .OrderByDescending(o => o.PlacedAtUtc)
                .ThenByDescending(o => o.Id))
            .ToListAsync();
        return rows.Select(ToSummary).ToList();
    }

    // Select only what the summary may show, so the address and email are never loaded.
    private static IQueryable<SummaryRow> SummaryRows(IQueryable<Order> orders) =>
        orders.Select(o => new SummaryRow(
            o.Id, o.ConfirmationCode, o.PlacedAtUtc, o.Status, o.Channel, o.Total,
            o.Items.OrderBy(i => i.Id).Select(i => new OrderConfirmationLine(i.ProductName, i.UnitPrice, i.Quantity, i.LineTotal)).ToList()));

    private static OrderSummary ToSummary(SummaryRow row) =>
        new(row.ConfirmationCode, row.PlacedAtUtc, row.Status, row.Lines, row.Total, row.Channel);

    private sealed record SummaryRow(
        int Id, string ConfirmationCode, DateTime PlacedAtUtc, OrderStatus Status, OrderChannel Channel, decimal Total,
        List<OrderConfirmationLine> Lines);
}

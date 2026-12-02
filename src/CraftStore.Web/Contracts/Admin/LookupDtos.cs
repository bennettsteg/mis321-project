using System.ComponentModel.DataAnnotations;
using CraftStore.Web.Models;
using CraftStore.Web.Services.Orders;

namespace CraftStore.Web.Contracts.Admin;

public record CustomerLookupRequest([Required, MaxLength(256)] string Email);

public record OrderLookupRequest([Required, MaxLength(32)] string Code);

/// <summary>
/// A Customer Lookup hit: name and Orders only, deliberately no email, address, phone, hash or Cart.
/// </summary>
public record CustomerLookupResponse(string Name, IReadOnlyList<StaffOrderDto> Orders);

/// <summary>
/// One Order as shown on the Users page. Channel and Status are names ("InStore", "Returned"), not numbers.
/// </summary>
public record StaffOrderDto(
    string ConfirmationCode,
    DateTime PlacedAtUtc,
    string Channel,
    string Status,
    IReadOnlyList<StaffOrderLineDto> Lines,
    decimal Total)
{
    public static StaffOrderDto From(OrderSummary order) => new(
        order.ConfirmationCode,
        order.PlacedAtUtc,
        order.Channel.ToString(),
        order.Status.ToString(),
        order.Lines.Select(l => new StaffOrderLineDto(l.ProductName, l.UnitPrice, l.Quantity, l.LineTotal)).ToList(),
        order.Total);
}

public record StaffOrderLineDto(string ProductName, decimal UnitPrice, int Quantity, decimal LineTotal);

/// <summary>
/// A { message } body for Staff API misses and conflicts. Each lookup uses one fixed message, so a miss reveals
/// nothing.
/// </summary>
public record AdminMessage(string Message);

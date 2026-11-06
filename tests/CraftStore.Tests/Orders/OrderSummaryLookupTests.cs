using CraftStore.Web.Data;
using CraftStore.Web.Models;
using CraftStore.Web.Services.Orders;
using Microsoft.EntityFrameworkCore;

namespace CraftStore.Tests;

/// <summary>The Orders &amp; Returns page's data: a Customer's own Orders, and a Guest's single lookup by code.</summary>
public class OrderSummaryLookupTests
{
    private static CraftStoreDbContext CreateContext(string dbName)
    {
        var db = new CraftStoreDbContext(new DbContextOptionsBuilder<CraftStoreDbContext>().UseInMemoryDatabase(dbName).Options);
        db.Customers.AddRange(
            new Customer { Id = 1, Name = "Ada Lovelace", Email = "ada@example.test", PasswordHash = "unused" },
            new Customer { Id = 2, Name = "Grace Hopper", Email = "grace@example.test", PasswordHash = "unused" });
        db.SaveChanges();
        return db;
    }

    private static Order NewOrder(string code, DateTime placedAtUtc, int? customerId, OrderStatus status = OrderStatus.Placed, string product = "Acrylic Paint Set") => new()
    {
        ConfirmationCode = code,
        Channel = OrderChannel.Online,
        Status = status,
        PlacedAtUtc = placedAtUtc,
        CustomerId = customerId,
        ContactEmail = "someone@example.test",
        ShipName = "Someone",
        ShipAddressLine1 = "1 Main St",
        ShipCity = "Tuscaloosa",
        ShipState = "AL",
        ShipPostalCode = "35401",
        PaymentCardLast4 = "4242",
        Subtotal = 25.98m, ShippingFee = 5.99m, Tax = 2.08m, Total = 34.05m,
        Items = [new OrderItem { ProductId = 1, ProductName = product, UnitPrice = 12.99m, Quantity = 2, LineTotal = 25.98m }]
    };

    [Fact]
    public async Task CustomerOrders_AreTheirsOnly_NewestFirst()
    {
        await using var db = CreateContext(nameof(CustomerOrders_AreTheirsOnly_NewestFirst));
        db.Orders.AddRange(
            NewOrder("CS-AAAAAAA2", new DateTime(2026, 10, 1, 0, 0, 0, DateTimeKind.Utc), customerId: 1),
            NewOrder("CS-AAAAAAA3", new DateTime(2026, 11, 1, 0, 0, 0, DateTimeKind.Utc), customerId: 1),
            NewOrder("CS-AAAAAAA4", new DateTime(2026, 11, 2, 0, 0, 0, DateTimeKind.Utc), customerId: 2),   // someone else's
            NewOrder("CS-AAAAAAA5", new DateTime(2026, 11, 3, 0, 0, 0, DateTimeKind.Utc), customerId: null)); // a Guest's
        await db.SaveChangesAsync();

        var orders = await new OrderLookupService(db).GetOrdersForCustomerAsync(1);

        Assert.Equal(["CS-AAAAAAA3", "CS-AAAAAAA2"], orders.Select(o => o.ConfirmationCode));
    }

    [Fact]
    public async Task CustomerOrders_CarryStatusLinesAndTheSavedTotal()
    {
        await using var db = CreateContext(nameof(CustomerOrders_CarryStatusLinesAndTheSavedTotal));
        db.Orders.Add(NewOrder("CS-AAAAAAA2", new DateTime(2026, 10, 1, 0, 0, 0, DateTimeKind.Utc), 1, OrderStatus.Returned));
        await db.SaveChangesAsync();

        var order = Assert.Single(await new OrderLookupService(db).GetOrdersForCustomerAsync(1));

        Assert.Equal(OrderStatus.Returned, order.Status);
        Assert.Equal(34.05m, order.Total);
        Assert.Equal(new OrderConfirmationLine("Acrylic Paint Set", 12.99m, 2, 25.98m), Assert.Single(order.Lines));
    }

    [Fact]
    public async Task CustomerWithNoOrders_GetsAnEmptyList()
    {
        await using var db = CreateContext(nameof(CustomerWithNoOrders_GetsAnEmptyList));

        Assert.Empty(await new OrderLookupService(db).GetOrdersForCustomerAsync(2));
    }

    [Theory]
    [InlineData("cs-aaaaaaa2")]
    [InlineData("  CS-AAAAAAA2  ")]
    public async Task GuestLookup_FindsTheOrderWithItsStatus_IgnoringCaseAndSpaces(string typed)
    {
        await using var db = CreateContext($"{nameof(GuestLookup_FindsTheOrderWithItsStatus_IgnoringCaseAndSpaces)}-{typed}");
        db.Orders.Add(NewOrder("CS-AAAAAAA2", new DateTime(2026, 10, 1, 0, 0, 0, DateTimeKind.Utc), customerId: null, OrderStatus.Returned));
        await db.SaveChangesAsync();

        var summary = await new OrderLookupService(db).FindSummaryByConfirmationCodeAsync(typed);

        Assert.NotNull(summary);
        Assert.Equal("CS-AAAAAAA2", summary.ConfirmationCode);
        Assert.Equal(OrderStatus.Returned, summary.Status);
    }

    [Theory]
    [InlineData("CS-BBBBBBB2")]   // well-formed, no such Order
    [InlineData("CS-7K3P9QX0")]   // 0 is never used in codes
    [InlineData("' OR 1=1 --")]
    [InlineData("")]
    [InlineData(null)]
    public async Task GuestLookup_UnknownOrMalformedCodes_FindNothing(string? code)
    {
        await using var db = CreateContext($"{nameof(GuestLookup_UnknownOrMalformedCodes_FindNothing)}-{Guid.NewGuid()}");

        Assert.Null(await new OrderLookupService(db).FindSummaryByConfirmationCodeAsync(code));
    }

    [Fact]
    public void Summary_CannotCarryTheStreetAddressZipOrEmail()
    {
        var properties = typeof(OrderSummary).GetProperties().Select(p => p.Name).ToList();

        Assert.DoesNotContain(properties, p => p.Contains("Address") || p.Contains("Postal") || p.Contains("Email") || p.Contains("Ship"));
    }
}

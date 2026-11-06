using CraftStore.Web.Data;
using CraftStore.Web.Models;
using CraftStore.Web.Services.Orders;
using Microsoft.EntityFrameworkCore;

namespace CraftStore.Tests;

/// <summary>Finding an Order by its confirmation code, and what the confirmation view is allowed to carry.</summary>
public class OrderLookupServiceTests
{
    private const string Code = "CS-7K3P9QXM";

    private static CraftStoreDbContext CreateContext(string dbName)
    {
        var db = new CraftStoreDbContext(new DbContextOptionsBuilder<CraftStoreDbContext>().UseInMemoryDatabase(dbName).Options);
        db.Categories.Add(new Category { Id = 1, Name = "Paint" });
        db.Products.Add(new Product { Id = 1, Name = "Acrylic Paint Set", Price = 12.99m, CategoryId = 1, Aisle = "Aisle 5", StockQuantity = 10, Description = "Test product.", Brand = "Test Brand" });
        db.Orders.Add(new Order
        {
            ConfirmationCode = Code,
            Channel = OrderChannel.Online,
            Status = OrderStatus.Placed,
            PlacedAtUtc = new DateTime(2026, 11, 4, 15, 0, 0, DateTimeKind.Utc),
            ContactEmail = "ada@example.test",
            ShipName = "Ada Lovelace",
            ShipAddressLine1 = "1 Main St",
            ShipCity = "Tuscaloosa",
            ShipState = "AL",
            ShipPostalCode = "35401",
            PaymentCardLast4 = "4242",
            Subtotal = 25.98m, ShippingFee = 5.99m, Tax = 2.08m, Total = 34.05m,
            Items = [new OrderItem { ProductId = 1, ProductName = "Acrylic Paint Set", UnitPrice = 12.99m, Quantity = 2, LineTotal = 25.98m }]
        });
        db.SaveChanges();
        return db;
    }

    [Fact]
    public async Task FindsTheOrder_WithItsSavedLinesAndAmounts()
    {
        await using var db = CreateContext(nameof(FindsTheOrder_WithItsSavedLinesAndAmounts));

        var view = await new OrderLookupService(db).FindByConfirmationCodeAsync(Code);

        Assert.NotNull(view);
        Assert.Equal(("Ada Lovelace", "Tuscaloosa", "4242"), (view.ShipName, view.ShipCity, view.PaymentCardLast4));
        Assert.Equal(new OrderTotals(25.98m, 5.99m, 2.08m, 34.05m), view.Totals);
        Assert.Equal(new OrderConfirmationLine("Acrylic Paint Set", 12.99m, 2, 25.98m), Assert.Single(view.Lines));
    }

    [Theory]
    [InlineData("cs-7k3p9qxm")]
    [InlineData("  CS-7K3P9QXM  ")]
    public async Task IgnoresCaseAndSurroundingSpaces(string typed)
    {
        await using var db = CreateContext($"{nameof(IgnoresCaseAndSurroundingSpaces)}-{typed}");

        Assert.NotNull(await new OrderLookupService(db).FindByConfirmationCodeAsync(typed));
    }

    [Theory]
    [InlineData("CS-AAAAAAAA")]      // well-formed, no such Order
    [InlineData("CS-7K3P9QX")]       // too short
    [InlineData("CS-7K3P9QX0")]      // 0 is never used in codes
    [InlineData("7K3P9QXM")]         // no prefix
    [InlineData("' OR 1=1 --")]
    [InlineData("")]
    [InlineData(null)]
    public async Task UnknownOrMalformedCodes_FindNothing(string? code)
    {
        await using var db = CreateContext($"{nameof(UnknownOrMalformedCodes_FindNothing)}-{Guid.NewGuid()}");

        Assert.Null(await new OrderLookupService(db).FindByConfirmationCodeAsync(code));
    }

    [Fact]
    public void ConfirmationView_CannotCarryTheStreetAddressZipOrEmail()
    {
        var properties = typeof(OrderConfirmationView).GetProperties().Select(p => p.Name).ToList();

        Assert.DoesNotContain(properties, p => p.Contains("Address") || p.Contains("Postal") || p.Contains("State") || p.Contains("Email"));
        Assert.Contains(nameof(OrderConfirmationView.ShipName), properties);
        Assert.Contains(nameof(OrderConfirmationView.ShipCity), properties);
    }
}

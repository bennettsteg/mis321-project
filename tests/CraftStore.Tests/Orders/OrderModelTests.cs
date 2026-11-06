using CraftStore.Web.Data;
using CraftStore.Web.Models;
using Microsoft.EntityFrameworkCore;

namespace CraftStore.Tests;

/// <summary>The Order tables: an Order saves with its lines and keeps its own copies of names and prices.</summary>
public class OrderModelTests
{
    private static CraftStoreDbContext CreateContext(string dbName)
    {
        var options = new DbContextOptionsBuilder<CraftStoreDbContext>().UseInMemoryDatabase(dbName).Options;
        var db = new CraftStoreDbContext(options);
        db.Categories.Add(new Category { Id = 1, Name = "Paint" });
        db.Products.Add(new Product { Id = 1, Name = "Acrylic Paint Set", Price = 12.99m, CategoryId = 1, Aisle = "Aisle 5", StockQuantity = 10, Description = "Test product.", Brand = "Test Brand" });
        db.SaveChanges();
        return db;
    }

    private static Order NewOrder(string code) => new()
    {
        ConfirmationCode = code,
        Channel = OrderChannel.Online,
        Status = OrderStatus.Placed,
        PlacedAtUtc = new DateTime(2026, 11, 4, 12, 0, 0, DateTimeKind.Utc),
        ContactEmail = "guest@example.test",
        ShipName = "Ada Lovelace",
        ShipAddressLine1 = "1 Main St",
        ShipCity = "Tuscaloosa",
        ShipState = "AL",
        ShipPostalCode = "35401",
        PaymentCardLast4 = "4242",
        Subtotal = 25.98m,
        ShippingFee = 5.99m,
        Tax = 2.08m,
        Total = 34.05m,
        Items = [new OrderItem { ProductId = 1, ProductName = "Acrylic Paint Set", UnitPrice = 12.99m, Quantity = 2, LineTotal = 25.98m }]
    };

    [Fact]
    public async Task Order_SavesWithItsLines_AndReadsBackAllFourAmounts()
    {
        var dbName = nameof(Order_SavesWithItsLines_AndReadsBackAllFourAmounts);
        await using (var db = CreateContext(dbName))
        {
            db.Orders.Add(NewOrder("CS-TEST0001"));
            await db.SaveChangesAsync();
        }

        await using var fresh = new CraftStoreDbContext(
            new DbContextOptionsBuilder<CraftStoreDbContext>().UseInMemoryDatabase(dbName).Options);
        var order = await fresh.Orders.Include(o => o.Items).SingleAsync(o => o.ConfirmationCode == "CS-TEST0001");

        Assert.Equal(OrderChannel.Online, order.Channel);
        Assert.Null(order.CustomerId);   // a Guest Order
        Assert.Equal((25.98m, 5.99m, 2.08m, 34.05m), (order.Subtotal, order.ShippingFee, order.Tax, order.Total));
        var line = Assert.Single(order.Items);
        Assert.Equal((2, 12.99m, 25.98m), (line.Quantity, line.UnitPrice, line.LineTotal));
    }

    [Fact]
    public async Task OrderLine_KeepsThePriceAndName_WhenTheProductChangesLater()
    {
        await using var db = CreateContext(nameof(OrderLine_KeepsThePriceAndName_WhenTheProductChangesLater));
        db.Orders.Add(NewOrder("CS-TEST0002"));
        await db.SaveChangesAsync();

        var product = await db.Products.FindAsync(1);
        product!.Price = 99.00m;
        product.Name = "Renamed Paint Set";
        await db.SaveChangesAsync();

        var line = await db.OrderItems.SingleAsync();
        Assert.Equal(12.99m, line.UnitPrice);
        Assert.Equal("Acrylic Paint Set", line.ProductName);
    }

    [Fact]
    public void Model_RequiresUniqueConfirmationCodes()
    {
        using var db = CreateContext(nameof(Model_RequiresUniqueConfirmationCodes));
        var index = db.Model.FindEntityType(typeof(Order))!.GetIndexes()
            .Single(i => i.Properties.Single().Name == nameof(Order.ConfirmationCode));

        Assert.True(index.IsUnique);
    }
}

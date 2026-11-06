using CraftStore.Web.Data;
using CraftStore.Web.Models;
using CraftStore.Web.Services.Carts;
using Microsoft.EntityFrameworkCore;

namespace CraftStore.Tests;

/// <summary>CartService.ClearAsync, which Checkout calls after an Order is placed.</summary>
public class CartClearTests
{
    private const string GuestToken = "guest-token-for-clear-tests-aaaaaaaaaaaaaaa";

    private static CraftStoreDbContext CreateContext(string dbName)
    {
        var options = new DbContextOptionsBuilder<CraftStoreDbContext>().UseInMemoryDatabase(dbName).Options;
        var db = new CraftStoreDbContext(options);
        db.Categories.Add(new Category { Id = 1, Name = "Paint" });
        db.Products.AddRange(
            new Product { Id = 1, Name = "Acrylic Paint Set", Price = 12.99m, CategoryId = 1, Aisle = "Aisle 5", StockQuantity = 10, Description = "Test product.", Brand = "Test Brand" },
            new Product { Id = 2, Name = "Brush Pack", Price = 4.50m, CategoryId = 1, Aisle = "Aisle 5", StockQuantity = 10, Description = "Test product.", Brand = "Test Brand" });
        db.Customers.Add(new Customer { Id = 7, Name = "Test Shopper", Email = "shopper@example.test", PasswordHash = "unused" });
        db.SaveChanges();
        return db;
    }

    [Fact]
    public async Task Clear_EmptiesTheGuestCart_AndRemovesItsRows()
    {
        await using var db = CreateContext(nameof(Clear_EmptiesTheGuestCart_AndRemovesItsRows));
        var service = new CartService(db, TimeProvider.System);
        var guest = CartOwner.Guest(GuestToken);
        await service.AddAsync(guest, 1, 2);
        await service.AddAsync(guest, 2);

        await service.ClearAsync(guest);

        Assert.Empty((await service.GetCartAsync(guest)).Lines);
        Assert.Equal(0, await db.Carts.CountAsync());
        Assert.Equal(0, await db.CartItems.CountAsync());
    }

    [Fact]
    public async Task Clear_EmptiesOnlyThatOwnersCart()
    {
        await using var db = CreateContext(nameof(Clear_EmptiesOnlyThatOwnersCart));
        var service = new CartService(db, TimeProvider.System);
        var customer = CartOwner.Customer(7);
        var guest = CartOwner.Guest(GuestToken);
        await service.AddAsync(customer, 1);
        await service.AddAsync(guest, 2);

        await service.ClearAsync(customer);

        Assert.Empty((await service.GetCartAsync(customer)).Lines);
        Assert.Single((await service.GetCartAsync(guest)).Lines);
    }

    [Fact]
    public async Task Clear_WithNoCart_DoesNothing()
    {
        await using var db = CreateContext(nameof(Clear_WithNoCart_DoesNothing));
        var service = new CartService(db, TimeProvider.System);

        await service.ClearAsync(CartOwner.Guest(null));
        await service.ClearAsync(CartOwner.Customer(7));

        Assert.Equal(0, await db.Carts.CountAsync());
    }

    [Fact]
    public async Task AfterClear_AddingStartsAFreshCart()
    {
        await using var db = CreateContext(nameof(AfterClear_AddingStartsAFreshCart));
        var service = new CartService(db, TimeProvider.System);
        var customer = CartOwner.Customer(7);
        await service.AddAsync(customer, 1, 3);
        await service.ClearAsync(customer);

        await service.AddAsync(customer, 2);

        var line = Assert.Single((await service.GetCartAsync(customer)).Lines);
        Assert.Equal(2, line.ProductId);
        Assert.Equal(1, line.Quantity);
    }
}

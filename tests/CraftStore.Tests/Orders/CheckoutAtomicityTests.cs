using CraftStore.Web.Data;
using CraftStore.Web.Models;
using CraftStore.Web.Services.Carts;
using CraftStore.Web.Services.Orders;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace CraftStore.Tests;

/// <summary>
/// Placing an Order is all-or-nothing. These tests use SQLite in memory rather than the InMemory provider, because
/// only a real relational database has transactions (as MySQL does), and the transaction is what is being tested.
/// </summary>
public sealed class CheckoutAtomicityTests : IDisposable
{
    private const int PaintId = 1;   // added in the constructor: Acrylic Paint Set, 24 in stock
    private static readonly CartOwner Guest = CartOwner.Guest("guest-token-for-atomicity-tests-aaaaaaaaaaa");

    // An in-memory SQLite database lives as long as its connection is open; every context here shares it.
    private readonly SqliteConnection _connection = new("DataSource=:memory:");

    public CheckoutAtomicityTests()
    {
        _connection.Open();
        using var db = NewContext();
        db.Database.EnsureCreated();   // schema plus the store's seed data (Categories, Policies - not Products)
        db.Products.Add(new Product
        {
            Id = PaintId, Name = "Acrylic Paint Set", Price = 12.99m, CategoryId = 1, Aisle = "Aisle 5", StockQuantity = 24,
            Description = "Test product.", Brand = "Test Brand"
        });
        db.SaveChanges();
    }

    public void Dispose() => _connection.Dispose();

    private CraftStoreDbContext NewContext(params IInterceptor[] interceptors) =>
        new(new DbContextOptionsBuilder<CraftStoreDbContext>().UseSqlite(_connection).AddInterceptors(interceptors).Options);

    private static CheckoutForm ValidForm() => new()
    {
        Email = "ada@example.test", FullName = "Ada Lovelace", AddressLine1 = "1 Main St", City = "Tuscaloosa",
        State = "AL", PostalCode = "35401", CardName = "Ada Lovelace", CardNumber = "4242424242424242",
        CardExpiry = "12/27", CardCvc = "123"
    };

    [Fact]
    public async Task SomeoneElseBuyingTheStockAtTheSameMoment_PlacesNothingAtAll()
    {
        var rival = new RivalPurchase(NewContext, PaintId);
        await using var db = NewContext(rival);
        var clock = new TestClock();
        var carts = new CartService(db, clock);
        var checkout = new CheckoutService(db, carts, clock);
        await carts.AddAsync(Guest, PaintId, 2);
        rival.Armed = true;   // the next save is Checkout's; the rival buys one unit just before it

        var result = await checkout.PlaceOrderAsync(Guest, ValidForm());

        Assert.Equal(CheckoutOutcome.CartNeedsReview, result.Outcome);
        await using var fresh = NewContext();
        Assert.Equal(0, await fresh.Orders.CountAsync());
        Assert.Equal(0, await fresh.OrderItems.CountAsync());
        Assert.Equal(23, (await fresh.Products.SingleAsync(p => p.Id == PaintId)).StockQuantity);   // only the rival's sale
        Assert.Equal(1, await fresh.Carts.CountAsync());   // the shopper's Cart is untouched
    }

    [Fact]
    public async Task WithoutARival_TheSameCheckoutIsPlaced()
    {
        await using var db = NewContext();
        var clock = new TestClock();
        var carts = new CartService(db, clock);
        await carts.AddAsync(Guest, PaintId, 2);

        var result = await new CheckoutService(db, carts, clock).PlaceOrderAsync(Guest, ValidForm());

        Assert.Equal(CheckoutOutcome.Placed, result.Outcome);
        await using var fresh = NewContext();
        Assert.Equal(1, await fresh.Orders.CountAsync());
        Assert.Equal(22, (await fresh.Products.SingleAsync(p => p.Id == PaintId)).StockQuantity);
        Assert.Equal(0, await fresh.Carts.CountAsync());
    }

    /// <summary>Just before the next save, another "request" (its own DbContext) buys one unit of the Product.</summary>
    private sealed class RivalPurchase(Func<IInterceptor[], CraftStoreDbContext> newContext, int productId) : SaveChangesInterceptor
    {
        public bool Armed { get; set; }

        public override async ValueTask<InterceptionResult<int>> SavingChangesAsync(
            DbContextEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
        {
            if (Armed)
            {
                Armed = false;
                await using var other = newContext([]);
                (await other.Products.SingleAsync(p => p.Id == productId, cancellationToken)).StockQuantity -= 1;
                await other.SaveChangesAsync(cancellationToken);
            }
            return result;
        }
    }
}

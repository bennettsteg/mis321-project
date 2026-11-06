using CraftStore.Web.Data;
using CraftStore.Web.Models;
using CraftStore.Web.Services.Carts;
using CraftStore.Web.Services.Orders;
using Microsoft.EntityFrameworkCore;

namespace CraftStore.Tests;

/// <summary>
/// CheckoutService against an in-memory database: validation, stock and price re-checks, and placing the Order
/// (saved with copied amounts, stock reduced, Cart cleared). The clock is 7 Oct 2026 (see <see cref="TestClock"/>).
/// </summary>
public class CheckoutServiceTests
{
    private const int PaintId = 1;     // $12.99, 10 in stock
    private const int BrushesId = 2;   // $4.50, 3 in stock
    private const int CustomerId = 7;
    private static readonly CartOwner Guest = CartOwner.Guest("guest-token-for-checkout-tests-aaaaaaaaaaaa");

    private static CheckoutForm ValidForm() => new()
    {
        Email = "ada@example.test",
        FullName = "Ada Lovelace",
        AddressLine1 = "1 Main St",
        City = "Tuscaloosa",
        State = "AL",
        PostalCode = "35401",
        CardName = "Ada Lovelace",
        CardNumber = "4242 4242 4242 4242",
        CardExpiry = "12/27",
        CardCvc = "123"
    };

    private sealed class Store : IAsyncDisposable
    {
        public required CraftStoreDbContext Db { get; init; }
        public required CartService Carts { get; init; }
        public required CheckoutService Checkout { get; init; }
        public required string DbName { get; init; }

        /// <summary>A second, independent context on the same database, to look at what was really saved.</summary>
        public CraftStoreDbContext Fresh() =>
            new(new DbContextOptionsBuilder<CraftStoreDbContext>().UseInMemoryDatabase(DbName).Options);

        public ValueTask DisposeAsync() => Db.DisposeAsync();
    }

    private static Store CreateStore(string dbName)
    {
        var options = new DbContextOptionsBuilder<CraftStoreDbContext>()
            .UseInMemoryDatabase(dbName)
            .Options;
        var db = new CraftStoreDbContext(options);
        db.Categories.Add(new Category { Id = 1, Name = "Paint" });
        db.Products.AddRange(
            new Product { Id = PaintId, Name = "Acrylic Paint Set", Price = 12.99m, CategoryId = 1, Aisle = "Aisle 5", StockQuantity = 10, Description = "Test product.", Brand = "Test Brand" },
            new Product { Id = BrushesId, Name = "Brush Pack", Price = 4.50m, CategoryId = 1, Aisle = "Aisle 5", StockQuantity = 3, Description = "Test product.", Brand = "Test Brand" });
        db.Customers.Add(new Customer { Id = CustomerId, Name = "Ada Lovelace", Email = "ada@example.test", PasswordHash = "unused" });
        db.SaveChanges();

        var clock = new TestClock();
        var carts = new CartService(db, clock);
        return new Store { Db = db, Carts = carts, Checkout = new CheckoutService(db, carts, clock), DbName = dbName };
    }

    private static async Task<int> StockOfAsync(Store store, int productId)
    {
        await using var fresh = store.Fresh();
        return (await fresh.Products.SingleAsync(p => p.Id == productId)).StockQuantity;
    }

    private static async Task<int> OrderCountAsync(Store store)
    {
        await using var fresh = store.Fresh();
        return await fresh.Orders.CountAsync();
    }

    // ---- Placing an Order ----

    [Fact]
    public async Task Guest_PlacesAnOrder_SavedWithCopiedLinesAndAllFourAmounts()
    {
        await using var store = CreateStore(nameof(Guest_PlacesAnOrder_SavedWithCopiedLinesAndAllFourAmounts));
        await store.Carts.AddAsync(Guest, PaintId, 2);    // 25.98
        await store.Carts.AddAsync(Guest, BrushesId, 1);  //  4.50

        var result = await store.Checkout.PlaceOrderAsync(Guest, ValidForm());

        Assert.Equal(CheckoutOutcome.Placed, result.Outcome);
        await using var fresh = store.Fresh();
        var order = await fresh.Orders.Include(o => o.Items).SingleAsync();
        Assert.Equal(result.ConfirmationCode, order.ConfirmationCode);
        Assert.Equal(OrderChannel.Online, order.Channel);
        Assert.Equal(OrderStatus.Placed, order.Status);
        Assert.Null(order.CustomerId);
        Assert.Equal(new DateTime(2026, 10, 7, 9, 0, 0), order.PlacedAtUtc);
        Assert.Equal((30.48m, 5.99m, 2.44m, 38.91m), (order.Subtotal, order.ShippingFee, order.Tax, order.Total));
        Assert.Collection(order.Items.OrderBy(i => i.ProductId),
            i => Assert.Equal(("Acrylic Paint Set", 12.99m, 2, 25.98m), (i.ProductName, i.UnitPrice, i.Quantity, i.LineTotal)),
            i => Assert.Equal(("Brush Pack", 4.50m, 1, 4.50m), (i.ProductName, i.UnitPrice, i.Quantity, i.LineTotal)));
    }

    [Fact]
    public async Task PlacingAnOrder_ReducesStock_AndClearsTheCart()
    {
        await using var store = CreateStore(nameof(PlacingAnOrder_ReducesStock_AndClearsTheCart));
        await store.Carts.AddAsync(Guest, PaintId, 4);
        await store.Carts.AddAsync(Guest, BrushesId, 3);

        await store.Checkout.PlaceOrderAsync(Guest, ValidForm());

        Assert.Equal(6, await StockOfAsync(store, PaintId));
        Assert.Equal(0, await StockOfAsync(store, BrushesId));
        Assert.Empty((await store.Carts.GetCartAsync(Guest)).Lines);
        await using var fresh = store.Fresh();
        Assert.Equal(0, await fresh.Carts.CountAsync());
    }

    [Fact]
    public async Task Customer_Order_IsLinkedToTheirAccount()
    {
        await using var store = CreateStore(nameof(Customer_Order_IsLinkedToTheirAccount));
        var customer = CartOwner.Customer(CustomerId);
        await store.Carts.AddAsync(customer, PaintId);

        await store.Checkout.PlaceOrderAsync(customer, ValidForm());

        await using var fresh = store.Fresh();
        Assert.Equal(CustomerId, (await fresh.Orders.SingleAsync()).CustomerId);
    }

    [Fact]
    public async Task Order_StoresTidiedShippingDetails_AndOnlyTheCardsLastFourDigits()
    {
        await using var store = CreateStore(nameof(Order_StoresTidiedShippingDetails_AndOnlyTheCardsLastFourDigits));
        await store.Carts.AddAsync(Guest, PaintId);
        var form = ValidForm();
        form.FullName = "  Ada Lovelace ";
        form.State = "al";
        form.AddressLine2 = "   ";

        await store.Checkout.PlaceOrderAsync(Guest, form);

        await using var fresh = store.Fresh();
        var order = await fresh.Orders.SingleAsync();
        Assert.Equal("Ada Lovelace", order.ShipName);
        Assert.Equal("AL", order.ShipState);
        Assert.Null(order.ShipAddressLine2);
        Assert.Equal("4242", order.PaymentCardLast4);
    }

    [Fact]
    public async Task EachOrder_GetsItsOwnConfirmationCode()
    {
        await using var store = CreateStore(nameof(EachOrder_GetsItsOwnConfirmationCode));
        await store.Carts.AddAsync(Guest, PaintId);
        var first = await store.Checkout.PlaceOrderAsync(Guest, ValidForm());
        await store.Carts.AddAsync(Guest, PaintId);
        var second = await store.Checkout.PlaceOrderAsync(Guest, ValidForm());

        Assert.NotEqual(first.ConfirmationCode, second.ConfirmationCode);
    }

    [Fact]
    public async Task MatchingExpectedTotal_IsPlaced()
    {
        await using var store = CreateStore(nameof(MatchingExpectedTotal_IsPlaced));
        await store.Carts.AddAsync(Guest, PaintId);   // 12.99 + 5.99 + 1.04

        var result = await store.Checkout.PlaceOrderAsync(Guest, ValidForm(), expectedTotal: 20.02m);

        Assert.Equal(CheckoutOutcome.Placed, result.Outcome);
    }

    // ---- Refusing to place an Order (nothing is saved) ----

    [Fact]
    public async Task EmptyCart_PlacesNothing()
    {
        await using var store = CreateStore(nameof(EmptyCart_PlacesNothing));

        var result = await store.Checkout.PlaceOrderAsync(Guest, ValidForm());

        Assert.Equal(CheckoutOutcome.EmptyCart, result.Outcome);
        Assert.Equal(0, await OrderCountAsync(store));
    }

    [Fact]
    public async Task MissingFields_AreAllReported_AndNothingChanges()
    {
        await using var store = CreateStore(nameof(MissingFields_AreAllReported_AndNothingChanges));
        await store.Carts.AddAsync(Guest, PaintId, 2);

        var result = await store.Checkout.PlaceOrderAsync(Guest, new CheckoutForm());

        Assert.Equal(CheckoutOutcome.Invalid, result.Outcome);
        Assert.Equal(
            ["AddressLine1", "CardCvc", "CardExpiry", "CardName", "CardNumber", "City", "Email", "FullName", "PostalCode", "State"],
            result.Errors!.Keys.Order());
        Assert.Equal("Enter your email.", result.Errors["Email"]);
        Assert.Equal(0, await OrderCountAsync(store));
        Assert.Equal(10, await StockOfAsync(store, PaintId));
        Assert.Equal(2, (await store.Carts.GetCartAsync(Guest)).ItemCount);
    }

    [Theory]
    [InlineData(nameof(CheckoutForm.Email), "not-an-email", "Enter a valid email address.")]
    [InlineData(nameof(CheckoutForm.State), "Alabama", "Use the two-letter state code, e.g. AL.")]
    [InlineData(nameof(CheckoutForm.PostalCode), "3540", "Enter a 5-digit ZIP code, e.g. 35401.")]
    [InlineData(nameof(CheckoutForm.CardNumber), "4242 4242 4242 4241", "Enter a valid card number. For this demo, use 4242 4242 4242 4242.")]
    [InlineData(nameof(CheckoutForm.CardExpiry), "13/27", "Enter the expiry as MM/YY.")]
    [InlineData(nameof(CheckoutForm.CardExpiry), "09/26", "This card has expired.")]
    [InlineData(nameof(CheckoutForm.CardCvc), "12", "The security code is 3 or 4 digits.")]
    public async Task InvalidField_IsReportedWithAFriendlyMessage(string field, string value, string message)
    {
        await using var store = CreateStore($"{nameof(InvalidField_IsReportedWithAFriendlyMessage)}-{field}-{value}");
        await store.Carts.AddAsync(Guest, PaintId);
        var form = ValidForm();
        typeof(CheckoutForm).GetProperty(field)!.SetValue(form, value);

        var result = await store.Checkout.PlaceOrderAsync(Guest, form);

        Assert.Equal(CheckoutOutcome.Invalid, result.Outcome);
        Assert.Equal(message, Assert.Single(result.Errors!).Value);
        Assert.Equal(0, await OrderCountAsync(store));
    }

    [Fact]
    public async Task CardExpiringThisMonth_IsAccepted()
    {
        await using var store = CreateStore(nameof(CardExpiringThisMonth_IsAccepted));
        await store.Carts.AddAsync(Guest, PaintId);
        var form = ValidForm();
        form.CardExpiry = "10/26";

        Assert.Equal(CheckoutOutcome.Placed, (await store.Checkout.PlaceOrderAsync(Guest, form)).Outcome);
    }

    [Fact]
    public async Task SoldOutItem_SendsTheShopperBackToTheCart()
    {
        await using var store = CreateStore(nameof(SoldOutItem_SendsTheShopperBackToTheCart));
        await store.Carts.AddAsync(Guest, PaintId);
        await store.Carts.AddAsync(Guest, BrushesId);
        (await store.Db.Products.FindAsync(BrushesId))!.StockQuantity = 0;
        await store.Db.SaveChangesAsync();

        var result = await store.Checkout.PlaceOrderAsync(Guest, ValidForm());

        Assert.Equal(CheckoutOutcome.CartNeedsReview, result.Outcome);
        Assert.Equal(0, await OrderCountAsync(store));
        Assert.Equal(10, await StockOfAsync(store, PaintId));
    }

    [Fact]
    public async Task StockDroppedBelowTheCartQuantity_SendsTheShopperBackToTheCart()
    {
        await using var store = CreateStore(nameof(StockDroppedBelowTheCartQuantity_SendsTheShopperBackToTheCart));
        await store.Carts.AddAsync(Guest, PaintId, 5);
        (await store.Db.Products.FindAsync(PaintId))!.StockQuantity = 2;
        await store.Db.SaveChangesAsync();

        var result = await store.Checkout.PlaceOrderAsync(Guest, ValidForm());

        Assert.Equal(CheckoutOutcome.CartNeedsReview, result.Outcome);
        Assert.Equal(0, await OrderCountAsync(store));
        Assert.Equal(2, await StockOfAsync(store, PaintId));
    }

    [Fact]
    public async Task PriceChangedSinceTheShopperSawTheTotal_PlacesNothing()
    {
        await using var store = CreateStore(nameof(PriceChangedSinceTheShopperSawTheTotal_PlacesNothing));
        await store.Carts.AddAsync(Guest, PaintId);
        var shown = (await store.Carts.GetCartAsync(Guest)).Totals.Total;
        (await store.Db.Products.FindAsync(PaintId))!.Price = 14.99m;
        await store.Db.SaveChangesAsync();

        var result = await store.Checkout.PlaceOrderAsync(Guest, ValidForm(), expectedTotal: shown);

        Assert.Equal(CheckoutOutcome.TotalChanged, result.Outcome);
        Assert.Equal(0, await OrderCountAsync(store));
        Assert.Single((await store.Carts.GetCartAsync(Guest)).Lines);
    }
}

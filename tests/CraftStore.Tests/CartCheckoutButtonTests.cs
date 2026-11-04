namespace CraftStore.Tests;

/// <summary>The Cart page offers "Proceed to Checkout" only when the Cart can actually be checked out.</summary>
public class CartCheckoutButtonTests : CartTestBase
{
    private const string CheckoutLink = "href=\"/Checkout\"";

    public CartCheckoutButtonTests(CraftStoreWebApplicationFactory factory) : base(factory)
    {
    }

    [Fact]
    public async Task CartWithInStockItems_ShowsProceedToCheckout()
    {
        var id = await SeedProductAsync("Glue Sticks", 3.00m, stock: 5);
        var browser = _factory.CreateBrowser();
        await AddAsync(browser, id);

        var html = await CartPageAsync(browser);

        Assert.Contains("Proceed to Checkout", html);
        Assert.Contains(CheckoutLink, html);
    }

    [Fact]
    public async Task EmptyCart_ShowsTheFriendlyMessage_AndNoCheckoutLink()
    {
        var html = await CartPageAsync(_factory.CreateBrowser());

        Assert.Contains("Your cart is empty.", html);
        Assert.DoesNotContain(CheckoutLink, html);
    }

    [Fact]
    public async Task CartWithASoldOutItem_HidesCheckout_UntilItIsRemoved()
    {
        var soldOut = await SeedProductAsync("Glitter Jar", 2.00m, stock: 3);
        var fine = await SeedProductAsync("Felt Sheets", 4.00m, stock: 3);
        var browser = _factory.CreateBrowser();
        await AddAsync(browser, soldOut);
        await AddAsync(browser, fine);
        await ChangeProductAsync(soldOut, p => p.StockQuantity = 0);

        var blocked = await CartPageAsync(browser);
        Assert.DoesNotContain(CheckoutLink, blocked);
        Assert.Contains("Remove out-of-stock items and update any reduced quantities to continue to Checkout.", blocked);

        await RemoveAsync(browser, soldOut);

        Assert.Contains(CheckoutLink, await CartPageAsync(browser));
    }

    [Fact]
    public async Task CartWithAQuantityReducedByStock_HidesCheckout_UntilTheShopperUpdatesIt()
    {
        var id = await SeedProductAsync("Pipe Cleaners", 1.50m, stock: 10);
        var browser = _factory.CreateBrowser();
        await AddAsync(browser, id);
        await SetQuantityAsync(browser, id, 5);
        await ChangeProductAsync(id, p => p.StockQuantity = 3);

        Assert.DoesNotContain(CheckoutLink, await CartPageAsync(browser));

        await SetQuantityAsync(browser, id, 3);   // what Update submits: the reduced quantity shown

        Assert.Contains(CheckoutLink, await CartPageAsync(browser));
    }
}

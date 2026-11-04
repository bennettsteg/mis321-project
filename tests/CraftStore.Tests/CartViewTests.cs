using CraftStore.Web.Services.Carts;

namespace CraftStore.Tests;

/// <summary>Cart totals and the Checkout gate, tested directly on the view model (no web host, no database).</summary>
public class CartViewTests
{
    private static CartLineView Line(int id, decimal price, int quantity, int stock = 100) =>
        new(id, $"Product {id}", "Aisle 1", price, Math.Min(quantity, stock), stock, quantity);

    [Fact]
    public void LineTotal_IsUnitPriceTimesQuantity()
    {
        Assert.Equal(38.97m, Line(1, 12.99m, 3).LineTotal);
    }

    [Fact]
    public void Subtotal_AndItemCount_AddUpEveryLine()
    {
        var cart = new CartView([Line(1, 12.99m, 3), Line(2, 6.00m, 2), Line(3, 0.10m, 1)]);

        Assert.Equal(51.07m, cart.Subtotal);   // 38.97 + 12.00 + 0.10
        Assert.Equal(6, cart.ItemCount);
    }

    [Fact]
    public void Subtotal_UsesTheStockLimitedQuantity_NotTheStoredOne()
    {
        var line = Line(1, 5.00m, quantity: 10, stock: 4);
        var cart = new CartView([line]);

        Assert.True(line.LimitedByStock);
        Assert.Equal(20.00m, cart.Subtotal);
    }

    [Fact]
    public void OutOfStockLine_AddsNothingToTheSubtotal_AndBlocksCheckout()
    {
        var soldOut = Line(2, 9.99m, quantity: 2, stock: 0);
        var cart = new CartView([Line(1, 5.00m, 1), soldOut]);

        Assert.True(soldOut.OutOfStock);
        Assert.Equal(5.00m, cart.Subtotal);
        Assert.False(cart.CanCheckout);
    }

    [Fact]
    public void EmptyCart_HasZeroTotals_AndCannotCheckOut()
    {
        Assert.Equal(0m, CartView.Empty.Subtotal);
        Assert.Equal(0, CartView.Empty.ItemCount);
        Assert.False(CartView.Empty.CanCheckout);
    }

    [Fact]
    public void CartWithOnlyInStockLines_CanCheckOut()
    {
        Assert.True(new CartView([Line(1, 5.00m, 1), Line(2, 2.50m, 4)]).CanCheckout);
    }

    [Fact]
    public void LineReducedByStock_BlocksCheckout_UntilTheShopperUpdatesIt()
    {
        Assert.False(new CartView([Line(1, 5.00m, quantity: 5, stock: 3)]).CanCheckout);
    }
}

using CraftStore.Web.Services.Carts;
using CraftStore.Web.Services.Orders;

namespace CraftStore.Tests;

/// <summary>Shipping, tax and total. Expected values are written out by hand so a rate change shows up here.</summary>
public class OrderPricingTests
{
    [Fact]
    public void Rates_AreTheAgreedStoreRates()
    {
        Assert.Equal(5.99m, OrderPricing.ShippingFee);
        Assert.Equal(0.08m, OrderPricing.SalesTaxRate);
    }

    [Fact]
    public void Total_IsSubtotalPlusFlatShippingPlusTaxOnTheSubtotalOnly()
    {
        var totals = OrderPricing.For(50.00m);

        Assert.Equal(50.00m, totals.Subtotal);
        Assert.Equal(5.99m, totals.Shipping);
        Assert.Equal(4.00m, totals.Tax);      // 8% of 50.00, not of 55.99
        Assert.Equal(59.99m, totals.Total);
    }

    [Theory]
    [InlineData("12.99", "1.04")]   // 1.0392 rounds down
    [InlineData("1.5625", "0.13")]  // exactly 0.125: half a cent rounds up, not to even
    [InlineData("0.06", "0.00")]    // 0.0048 rounds to nothing
    [InlineData("0.07", "0.01")]    // 0.0056 rounds up
    [InlineData("1234.56", "98.76")] // 98.7648
    public void Tax_IsRoundedToTheNearestCent(string subtotal, string expectedTax)
    {
        Assert.Equal(decimal.Parse(expectedTax), OrderPricing.For(decimal.Parse(subtotal)).Tax);
    }

    [Fact]
    public void ShippingFee_IsFlat_WhateverTheSubtotal()
    {
        Assert.Equal(5.99m, OrderPricing.For(0.50m).Shipping);
        Assert.Equal(5.99m, OrderPricing.For(999.99m).Shipping);
    }

    [Fact]
    public void EmptySubtotal_ChargesNothing()
    {
        Assert.Equal(OrderTotals.Zero, OrderPricing.For(0m));
    }

    [Fact]
    public void NegativeSubtotal_IsRejected()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => OrderPricing.For(-1m));
    }

    [Fact]
    public void CartTotals_UseTheSameRules()
    {
        var cart = new CartView([
            new CartLineView(1, "Paint Set", "Aisle 5", 12.99m, 2, 10, 2),   // 25.98
            new CartLineView(2, "Brushes", "Aisle 5", 4.50m, 1, 10, 1)]);    //  4.50

        var totals = cart.Totals;

        Assert.Equal(30.48m, totals.Subtotal);
        Assert.Equal(5.99m, totals.Shipping);
        Assert.Equal(2.44m, totals.Tax);     // 2.4384
        Assert.Equal(38.91m, totals.Total);
    }
}

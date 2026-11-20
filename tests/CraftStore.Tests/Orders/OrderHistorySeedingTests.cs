using CraftStore.Web.Data;
using CraftStore.Web.Models;
using CraftStore.Web.Services.Orders;
using Microsoft.EntityFrameworkCore;

namespace CraftStore.Tests;

/// <summary>
/// Ticket #28: the dev host seeds months of historical Orders across both Channels so Reporting has data, only in
/// Development and without duplicating on restart. Exercised through the real host, as <c>DevStaffSeedingTests</c> is.
/// </summary>
public class OrderHistorySeedingTests
{
    private class SeededDevFactory : CraftStoreWebApplicationFactory
    {
        public SeededDevFactory() { }
        protected SeededDevFactory(string databaseName) : base(databaseName) { }
        protected override bool SeedOrderHistory => true;
    }

    private sealed class RestartedSeededDevFactory(string databaseName) : SeededDevFactory(databaseName);

    private sealed class SeededProductionFactory : CraftStoreWebApplicationFactory
    {
        protected override string EnvironmentName => "Production";
        protected override bool SeedOrderHistory => true;
    }

    [Fact]
    public async Task Development_SeedsOrdersSpanningAtLeastNinetyDaysAcrossBothChannels()
    {
        using var factory = new SeededDevFactory();

        await factory.SeedAsync(async db =>
        {
            var orders = await db.Orders.ToListAsync();
            Assert.NotEmpty(orders);

            var span = orders.Max(o => o.PlacedAtUtc) - orders.Min(o => o.PlacedAtUtc);
            Assert.True(span >= TimeSpan.FromDays(90), $"History spans only {span.TotalDays:F0} days.");
            Assert.True(orders.Max(o => o.PlacedAtUtc) < DateTime.UtcNow, "Seeded Orders must be in the past.");

            Assert.Contains(orders, o => o.Channel == OrderChannel.Online);
            Assert.Contains(orders, o => o.Channel == OrderChannel.InStore);
            Assert.Contains(orders, o => o.Status == OrderStatus.Returned);
            Assert.True(orders.Select(o => o.PlacedAtUtc.Date).Distinct().Count() >= 90);
        });
    }

    [Fact]
    public async Task Development_SeededOrdersHaveValidCodesLinesAndTotals()
    {
        using var factory = new SeededDevFactory();

        await factory.SeedAsync(async db =>
        {
            var orders = await db.Orders.Include(o => o.Items).ToListAsync();
            var productIds = (await db.Products.Select(p => p.Id).ToListAsync()).ToHashSet();

            Assert.Equal(orders.Count, orders.Select(o => o.ConfirmationCode).Distinct().Count());
            Assert.All(orders, order =>
            {
                Assert.True(OrderConfirmationCode.HasValidShape(order.ConfirmationCode), order.ConfirmationCode);
                Assert.NotEmpty(order.Items);
                Assert.All(order.Items, item =>
                {
                    Assert.Contains(item.ProductId, productIds);
                    Assert.True(item.Quantity > 0);
                    Assert.Equal(item.UnitPrice * item.Quantity, item.LineTotal);
                });
                Assert.Equal(order.Items.Sum(i => i.LineTotal), order.Subtotal);
                Assert.Equal(order.Subtotal + order.ShippingFee + order.Tax, order.Total);
                Assert.Equal(OrderPricing.For(order.Subtotal).Tax, order.Tax);
                if (order.Channel == OrderChannel.InStore)
                    Assert.Equal(0m, order.ShippingFee);
            });
        });
    }

    [Fact]
    public async Task Development_SeedingIsIdempotentAcrossHostRestarts()
    {
        using var first = new SeededDevFactory();
        var countAfterFirstBoot = 0;
        await first.SeedAsync(async db => countAfterFirstBoot = await db.Orders.CountAsync());

        using var restarted = new RestartedSeededDevFactory(first.DatabaseName);
        await restarted.SeedAsync(async db => Assert.Equal(countAfterFirstBoot, await db.Orders.CountAsync()));
    }

    [Fact]
    public async Task Production_SeedsNoOrders()
    {
        using var factory = new SeededProductionFactory();

        await factory.SeedAsync(async db => Assert.Empty(await db.Orders.ToListAsync()));
    }
}

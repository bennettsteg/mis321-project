using CraftStore.Web.Data;
using CraftStore.Web.Models;
using CraftStore.Web.Services.Chat;
using CraftStore.Web.Services.Chat.Providers;
using CraftStore.Web.Services.Chat.Tools;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;

namespace CraftStore.Tests.Chat;

/// <summary>
/// Tier gating for the Guest confirmation-code Orders tool (issue #41; Cashier/Manager added by #43,
/// <see cref="CraftStore.Web.Services.Chat.ChatToolSets.ForStaffPortal"/>). Proves
/// <see cref="ChatOrchestrationService"/> never offers "lookupOrderByConfirmationCode" to a Customer and rejects a
/// crafted call (issue #34 user story 19: a guessed code must not work through chat), while Guest, Cashier and
/// Manager can use it end to end. SQLite in memory with <see cref="FakeChatModelClient"/>.
/// </summary>
public sealed class OrdersGuestLookupToolOrchestrationTests : IDisposable
{
    private readonly SqliteConnection _connection = new("DataSource=:memory:");

    public OrdersGuestLookupToolOrchestrationTests()
    {
        _connection.Open();
        using var db = NewContext();
        db.Database.EnsureCreated();
    }

    public void Dispose() => _connection.Dispose();

    private CraftStoreDbContext NewContext() =>
        new(new DbContextOptionsBuilder<CraftStoreDbContext>().UseSqlite(_connection).Options);

    private ChatOrchestrationService CreateServiceWithOrdersGuestLookupTool(FakeChatModelClient modelClient) =>
        new(modelClient, [new OrdersGuestLookupTool(NewContext())], NullLogger<ChatOrchestrationService>.Instance);

    private static ChatToolCall LookupCall(string confirmationCode) =>
        new("lookupOrderByConfirmationCode",
            "{\"queryTemplate\":\"SELECT o.ConfirmationCode, o.Status, oi.ProductName FROM Orders o JOIN OrderItems oi ON oi.OrderId = o.Id WHERE o.ConfirmationCode = @confirmationCode\",\"parameters\":{\"confirmationCode\":\"" + confirmationCode + "\"}}");

    private async Task SeedOrderAsync(string confirmationCode)
    {
        await using var context = NewContext();
        context.Products.Add(new Product
        {
            Id = 1,
            Name = "Acrylic Paint Set",
            Price = 19.99m,
            CategoryId = 1,
            Aisle = "Aisle 5",
            StockQuantity = 10,
            Description = "A starter set of acrylic paints.",
            Brand = "Prismatic"
        });
        context.Orders.Add(new Order
        {
            ConfirmationCode = confirmationCode,
            Channel = OrderChannel.Online,
            Status = OrderStatus.Placed,
            PlacedAtUtc = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc),
            CustomerId = null,
            ContactEmail = "guest@example.com",
            ShipName = "Guest Shopper",
            ShipAddressLine1 = "1 Main St",
            ShipCity = "Mobile",
            ShipState = "AL",
            ShipPostalCode = "36601",
            PaymentCardLast4 = "4242",
            Subtotal = 19.99m,
            ShippingFee = 4.99m,
            Tax = 1.50m,
            Total = 26.48m,
            Items = [new OrderItem { ProductId = 1, ProductName = "Acrylic Paint Set", UnitPrice = 19.99m, Quantity = 1, LineTotal = 19.99m }]
        });
        await context.SaveChangesAsync();
    }

    [Fact]
    public async Task GetReplyAsync_Guest_CanInvokeOrdersGuestLookupToolEndToEnd()
    {
        await SeedOrderAsync("GUEST1234");
        var modelClient = new FakeChatModelClient(
            ChatModelResult.FromToolCalls([LookupCall("GUEST1234")]),
            ChatModelResult.FromText("Your order is on its way.")
        );
        var service = CreateServiceWithOrdersGuestLookupTool(modelClient);

        var reply = await service.GetReplyAsync(IdentityTier.Guest, "What's the status of order GUEST1234?", []);

        Assert.Equal("Your order is on its way.", reply);
        Assert.Equal(2, modelClient.CallCount);
        var toolResultMessage = modelClient.MessagesPerCall[1][^1];
        Assert.Equal(ChatRole.Tool, toolResultMessage.Role);
        Assert.Contains("Acrylic Paint Set", toolResultMessage.Content);

        // The tool must actually be offered to Guest.
        Assert.Contains(modelClient.ToolsPerCall[0], t => t.Name == "lookupOrderByConfirmationCode");
    }

    [Fact]
    public async Task GetReplyAsync_CustomerTier_ToolIsNeitherOfferedNorInvokable()
    {
        // Issue #34 user story 19: unlike Guest/Cashier/Manager (next test), a Customer must never get this tool, so
        // an obtained or guessed code can't expose another's Order. Customers have their own Orders tool.
        await SeedOrderAsync("GUEST1234");
        var modelClient = new FakeChatModelClient(
            ChatModelResult.FromToolCalls([LookupCall("GUEST1234")]),
            ChatModelResult.FromText("I can't do that, but I can help with store questions.")
        );
        var service = CreateServiceWithOrdersGuestLookupTool(modelClient);

        var reply = await service.GetReplyAsync(IdentityTier.Customer, "What's the status of order GUEST1234?", []);

        Assert.Equal("I can't do that, but I can help with store questions.", reply);

        // Not offered: the tool definition never appears in what the model was shown for this tier.
        Assert.DoesNotContain(modelClient.ToolsPerCall[0], t => t.Name == "lookupOrderByConfirmationCode");

        // Not invokable: a crafted direct call naming it is rejected, never executed.
        var toolResultMessage = modelClient.MessagesPerCall[1][^1];
        Assert.Equal(ChatRole.Tool, toolResultMessage.Role);
        Assert.Contains("not available", toolResultMessage.Content);
    }

    [Theory]
    [InlineData(IdentityTier.Cashier)]
    [InlineData(IdentityTier.Manager)]
    public async Task GetReplyAsync_StaffTiers_CanInvokeOrdersGuestLookupToolEndToEnd(IdentityTier tier)
    {
        // Issue #43: on the Staff Portal this is the "Orders" tool for Cashier and Manager, looking up any Order at
        // the counter.
        await SeedOrderAsync("GUEST1234");
        var modelClient = new FakeChatModelClient(
            ChatModelResult.FromToolCalls([LookupCall("GUEST1234")]),
            ChatModelResult.FromText("That order is on its way.")
        );
        var service = CreateServiceWithOrdersGuestLookupTool(modelClient);

        var reply = await service.GetReplyAsync(tier, "What's the status of order GUEST1234?", []);

        Assert.Equal("That order is on its way.", reply);
        Assert.Contains(modelClient.ToolsPerCall[0], t => t.Name == "lookupOrderByConfirmationCode");
        var toolResultMessage = modelClient.MessagesPerCall[1][^1];
        Assert.Contains("Acrylic Paint Set", toolResultMessage.Content);
    }
}

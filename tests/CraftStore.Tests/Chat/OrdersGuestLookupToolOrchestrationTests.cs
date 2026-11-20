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
/// Orchestration-level tier-gating tests for the Guest confirmation-code Orders tool (issue #41; Cashier/Manager
/// access added by issue #43 - see <see cref="CraftStore.Web.Services.Chat.ChatToolSets.ForStaffPortal"/>).
/// Proves two things a tool-execution test alone can't: that <see cref="ChatOrchestrationService"/> never even
/// offers "lookupOrderByConfirmationCode" to a Customer's tool list, and that a crafted direct call naming it is
/// rejected instead of invoked for that tier - closing the cross-customer side channel called out in issue #34's
/// user story 19 (a Customer who obtains or guesses another Customer's confirmation code must not be able to use
/// it through chat) - while Guest, Cashier, and Manager can all invoke it end to end. Mirrors
/// <see cref="ChatOrchestrationServiceTests"/>'s pattern: SQLite in memory, no real model
/// (<see cref="FakeChatModelClient"/> scripts it).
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
        // Issue #34's user story 19: a Customer who obtains or guesses another Customer's confirmation code must
        // not be able to use it through chat - unlike Guest/Cashier/Manager (see the test below), a Customer must
        // never get this tool, because they have their own Customer-scoped Orders tool and no legitimate reason
        // to look up an Order by a code that isn't their own.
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
        // Issue #43: at the Staff Portal chat endpoint, this confirmation-code lookup tool is "the Orders tool"
        // for both Cashier and Manager - a staff member looking up any customer's order at the counter, same
        // query shape as the Guest-facing storefront lookup.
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

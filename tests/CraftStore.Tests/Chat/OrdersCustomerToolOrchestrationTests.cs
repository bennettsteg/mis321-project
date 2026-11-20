using CraftStore.Web.Data;
using CraftStore.Web.Models;
using CraftStore.Web.Services.Chat;
using CraftStore.Web.Services.Chat.Providers;
using CraftStore.Web.Services.Chat.Tools;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;

namespace CraftStore.Tests;

/// <summary>
/// Orchestration tests for the Customer-scoped Orders tool (issue #40). The headline property under test: a
/// Customer-tier tool call can never resolve to another Customer's Orders, no matter what the model's generated
/// query claims to filter by - either the real, session-derived customerId is the only value ever bound (so the
/// model's own query text is irrelevant to which Customer's rows come back), or the call is rejected outright
/// before any query runs. No real model is involved; <see cref="FakeChatModelClient"/> scripts what "the model"
/// says, per this project's established testing pattern (see <see cref="ChatOrchestrationServiceTests"/>). Uses
/// SQLite in memory, not the EF Core InMemory provider, because the Orders tool executes real,
/// ADO.NET-parameter-bound SQL.
/// </summary>
public sealed class OrdersCustomerToolOrchestrationTests : IDisposable
{
    private readonly SqliteConnection _connection = new("DataSource=:memory:");
    private int _customerAId;
    private int _customerBId;

    public OrdersCustomerToolOrchestrationTests()
    {
        _connection.Open();
        using var db = NewContext();
        db.Database.EnsureCreated();
        SeedOrders(db);
    }

    public void Dispose() => _connection.Dispose();

    private CraftStoreDbContext NewContext() =>
        new(new DbContextOptionsBuilder<CraftStoreDbContext>().UseSqlite(_connection).Options);

    private void SeedOrders(CraftStoreDbContext db)
    {
        var category = new Category { Name = "Paint" };
        db.Categories.Add(category);
        var product = new Product
        {
            Name = "Acrylic Paint Set", Price = 20m, CategoryId = category.Id, Category = category,
            Aisle = "Aisle 5", StockQuantity = 10, Description = "Paint set", Brand = "CraftCo"
        };
        db.Products.Add(product);

        var customerA = new Customer { Name = "Customer A", Email = "customer-a@example.com", PasswordHash = "hash-a" };
        var customerB = new Customer { Name = "Customer B", Email = "customer-b@example.com", PasswordHash = "hash-b" };
        db.Customers.AddRange(customerA, customerB);
        db.SaveChanges();

        _customerAId = customerA.Id;
        _customerBId = customerB.Id;

        db.Orders.Add(new Order
        {
            ConfirmationCode = "ORD-AAA111",
            Channel = OrderChannel.Online,
            Status = OrderStatus.Placed,
            PlacedAtUtc = DateTime.UtcNow,
            CustomerId = customerA.Id,
            ContactEmail = customerA.Email,
            ShipName = "Customer A", ShipAddressLine1 = "1 Main St", ShipCity = "Tuscaloosa", ShipState = "AL", ShipPostalCode = "35401",
            PaymentCardLast4 = "1111",
            Subtotal = 20m, ShippingFee = 5m, Tax = 1.5m, Total = 26.5m,
            Items = [new OrderItem { ProductId = product.Id, ProductName = product.Name, UnitPrice = 20m, Quantity = 1, LineTotal = 20m }]
        });

        db.Orders.Add(new Order
        {
            ConfirmationCode = "ORD-BBB222",
            Channel = OrderChannel.Online,
            Status = OrderStatus.Placed,
            PlacedAtUtc = DateTime.UtcNow,
            CustomerId = customerB.Id,
            ContactEmail = customerB.Email,
            ShipName = "Customer B", ShipAddressLine1 = "2 Main St", ShipCity = "Tuscaloosa", ShipState = "AL", ShipPostalCode = "35401",
            PaymentCardLast4 = "2222",
            Subtotal = 40m, ShippingFee = 5m, Tax = 2.7m, Total = 47.7m,
            Items = [new OrderItem { ProductId = product.Id, ProductName = product.Name, UnitPrice = 40m, Quantity = 2, LineTotal = 80m }]
        });

        db.SaveChanges();
    }

    private ChatOrchestrationService CreateService(FakeChatModelClient modelClient) =>
        new(modelClient, [new OrdersCustomerTool(NewContext())], NullLogger<ChatOrchestrationService>.Instance);

    private static ChatToolCall OrdersCallWithParameters(string parametersJson) =>
        new("queryMyOrders",
            "{\"queryTemplate\":\"SELECT ConfirmationCode, Status, Total FROM Orders WHERE CustomerId = @customerId\",\"parameters\":" + parametersJson + "}");

    [Fact]
    public async Task GetReplyAsync_CustomerAsksAboutTheirOwnOrders_SeesOnlyTheirOwnOrder()
    {
        var modelClient = new FakeChatModelClient(
            ChatModelResult.FromToolCalls([OrdersCallWithParameters("{}")]),
            ChatModelResult.FromText("Your order ORD-AAA111 has been placed.")
        );
        var service = CreateService(modelClient);

        var reply = await service.GetReplyAsync(IdentityTier.Customer, "What's the status of my order?", [], customerId: _customerAId);

        Assert.Equal("Your order ORD-AAA111 has been placed.", reply);
        var toolResultMessage = modelClient.MessagesPerCall[1][^1];
        Assert.Equal(ChatRole.Tool, toolResultMessage.Role);
        Assert.Contains("ORD-AAA111", toolResultMessage.Content);
        Assert.DoesNotContain("ORD-BBB222", toolResultMessage.Content);
    }

    [Fact]
    public async Task GetReplyAsync_ModelTriesToFilterByAnotherCustomersId_StillOnlyEverSeesTheCallersOwnOrders()
    {
        // The model's query template filters by @customerId (as instructed), but it also tries to supply a
        // parameter value for that same system-reserved placeholder - Customer B's id - hoping to read Customer
        // B's Orders while Customer A is signed in. The validator must reject this outright; no Order from
        // either Customer leaks into the fed-back tool result.
        var crossCustomerCall = OrdersCallWithParameters($"{{\"customerId\":{_customerBId}}}");
        var modelClient = new FakeChatModelClient(
            ChatModelResult.FromToolCalls([crossCustomerCall]),
            ChatModelResult.FromText("I couldn't look that up.")
        );
        var service = CreateService(modelClient);

        var reply = await service.GetReplyAsync(IdentityTier.Customer, "Show me order ORD-BBB222", [], customerId: _customerAId);

        Assert.Equal("I couldn't look that up.", reply);
        var toolResultMessage = modelClient.MessagesPerCall[1][^1];
        Assert.Equal(ChatRole.Tool, toolResultMessage.Role);
        Assert.Contains("rejected", toolResultMessage.Content);
        Assert.DoesNotContain("ORD-AAA111", toolResultMessage.Content);
        Assert.DoesNotContain("ORD-BBB222", toolResultMessage.Content);
    }

    [Fact]
    public async Task GetReplyAsync_ModelOmitsTheCustomerIdFilterEntirely_IsRejectedRatherThanReturningEveryCustomersOrders()
    {
        var unscopedCall = new ChatToolCall(
            "queryMyOrders",
            """{"queryTemplate":"SELECT ConfirmationCode, Status, Total FROM Orders","parameters":{}}""");
        var modelClient = new FakeChatModelClient(
            ChatModelResult.FromToolCalls([unscopedCall]),
            ChatModelResult.FromText("I couldn't look that up.")
        );
        var service = CreateService(modelClient);

        var reply = await service.GetReplyAsync(IdentityTier.Customer, "List every order ever placed", [], customerId: _customerAId);

        Assert.Equal("I couldn't look that up.", reply);
        var toolResultMessage = modelClient.MessagesPerCall[1][^1];
        Assert.DoesNotContain("ORD-AAA111", toolResultMessage.Content);
        Assert.DoesNotContain("ORD-BBB222", toolResultMessage.Content);
    }

    [Theory]
    [InlineData(IdentityTier.Guest)]
    [InlineData(IdentityTier.Cashier)]
    [InlineData(IdentityTier.Manager)]
    public async Task GetReplyAsync_NonCustomerTiers_DoNotHaveTheOrdersToolAvailable(IdentityTier tier)
    {
        var modelClient = new FakeChatModelClient(
            ChatModelResult.FromToolCalls([OrdersCallWithParameters("{}")]),
            ChatModelResult.FromText("I can't help with that.")
        );
        var service = CreateService(modelClient);

        var reply = await service.GetReplyAsync(tier, "What's the status of my order?", []);

        Assert.Equal("I can't help with that.", reply);
        var toolResultMessage = modelClient.MessagesPerCall[1][^1];
        Assert.Contains("not available", toolResultMessage.Content);
    }
}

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
/// Orchestration tests for the issue #37 rewrite: dispatch through the self-registering <see cref="IChatTool"/>
/// framework - Policy, Products (issue #38), and Inventory (issue #39) tools; Orders is out of scope, see issue
/// #40/#41 - tier gating, the one-retry-then-fail-closed sequence, and row-cap/truncation. No real model is
/// involved - <see cref="FakeChatModelClient"/> scripts what "the model" says, per the project's established
/// testing pattern. Uses SQLite in memory (not the EF Core InMemory provider) because these tools execute real,
/// ADO.NET-parameter-bound SQL - see <see cref="CheckoutAtomicityTests"/> for the same rationale elsewhere in
/// this suite.
/// </summary>
public sealed class ChatOrchestrationServiceTests : IDisposable
{
    private readonly SqliteConnection _connection = new("DataSource=:memory:");

    public ChatOrchestrationServiceTests()
    {
        _connection.Open();
        using var db = NewContext();
        db.Database.EnsureCreated(); // schema plus SeedData's "returns"/"exchanges" PolicyDocuments rows
    }

    public void Dispose() => _connection.Dispose();

    private CraftStoreDbContext NewContext() =>
        new(new DbContextOptionsBuilder<CraftStoreDbContext>().UseSqlite(_connection).Options);

    private ChatOrchestrationService CreateService(FakeChatModelClient modelClient, params IChatTool[] tools) =>
        new(modelClient, tools, NullLogger<ChatOrchestrationService>.Instance);

    private ChatOrchestrationService CreateServiceWithPolicyTool(FakeChatModelClient modelClient) =>
        CreateService(modelClient, new PolicyTool(NewContext()));

    private ChatOrchestrationService CreateServiceWithProductsTool(FakeChatModelClient modelClient) =>
        CreateService(modelClient, new ProductsTool(NewContext()));

    private ChatOrchestrationService CreateServiceWithInventoryTool(FakeChatModelClient modelClient) =>
        CreateService(modelClient, new InventoryTool(NewContext()));

    private static ChatToolCall PolicyCall(string key) =>
        new("queryPolicy",
            "{\"queryTemplate\":\"SELECT Key, Title, Content FROM PolicyDocuments WHERE Key = @key\",\"parameters\":{\"key\":\"" + key + "\"}}");

    private static ChatToolCall ProductsCall(string name) =>
        new("queryProducts",
            "{\"queryTemplate\":\"SELECT Name, Price, Aisle, StockQuantity FROM Products WHERE Name LIKE @name\",\"parameters\":{\"name\":\"" + name + "\"}}");

    private static ChatToolCall InventoryCall(string name) =>
        new("queryInventory",
            "{\"queryTemplate\":\"SELECT Name, Aisle, StockQuantity FROM Products WHERE Name LIKE @name\",\"parameters\":{\"name\":\"" + name + "\"}}");

    [Fact]
    public async Task GetReplyAsync_ExecutesPolicyToolForGuestAndReturnsFinalText()
    {
        var modelClient = new FakeChatModelClient(
            ChatModelResult.FromToolCalls([PolicyCall("returns")]),
            ChatModelResult.FromText("You can return items within 30 days.")
        );
        var service = CreateServiceWithPolicyTool(modelClient);

        var reply = await service.GetReplyAsync(IdentityTier.Guest, "What's your return policy?", []);

        Assert.Equal("You can return items within 30 days.", reply);
        Assert.Equal(2, modelClient.CallCount);
        var toolResultMessage = modelClient.MessagesPerCall[1][^1];
        Assert.Equal(ChatRole.Tool, toolResultMessage.Role);
        Assert.Contains("Return Policy", toolResultMessage.Content);
    }

    [Fact]
    public async Task GetReplyAsync_SystemPrompt_CoversProductsOrdersAndPolicyNotJustPolicy()
    {
        // The prompt predates ProductsTool/InventoryTool/OrdersCustomerTool/OrdersGuestLookupTool (issue #37's
        // Policy-only prompt); it must now describe the assistant's actual current scope, not just policy.
        var modelClient = new FakeChatModelClient(ChatModelResult.FromText("Hi, how can I help?"));
        var service = CreateServiceWithPolicyTool(modelClient);

        await service.GetReplyAsync(IdentityTier.Guest, "hello", []);

        var systemMessage = modelClient.MessagesPerCall[0][0];
        Assert.Equal(ChatRole.System, systemMessage.Role);
        Assert.Contains("aisle", systemMessage.Content, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("order", systemMessage.Content, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("policy", systemMessage.Content, StringComparison.OrdinalIgnoreCase);
    }

    [Theory]
    [InlineData(IdentityTier.Guest)]
    [InlineData(IdentityTier.Customer)]
    [InlineData(IdentityTier.Cashier)]
    [InlineData(IdentityTier.Manager)]
    public async Task GetReplyAsync_PolicyTool_AvailableToEveryTier(IdentityTier tier)
    {
        var modelClient = new FakeChatModelClient(
            ChatModelResult.FromToolCalls([PolicyCall("exchanges")]),
            ChatModelResult.FromText("Exchanges are accepted within 30 days.")
        );
        var service = CreateServiceWithPolicyTool(modelClient);

        var reply = await service.GetReplyAsync(tier, "What's your exchange policy?", []);

        Assert.Equal("Exchanges are accepted within 30 days.", reply);
        var toolResultMessage = modelClient.MessagesPerCall[1][^1];
        Assert.Contains("Exchange Policy", toolResultMessage.Content);
    }

    [Theory]
    [InlineData(IdentityTier.Guest)]
    [InlineData(IdentityTier.Customer)]
    [InlineData(IdentityTier.Cashier)]
    [InlineData(IdentityTier.Manager)]
    public async Task GetReplyAsync_ProductsTool_AvailableToEveryTier(IdentityTier tier)
    {
        await using var seedContext = NewContext();
        seedContext.Products.Add(new Product
        {
            Name = "Acrylic Paint Set",
            Price = 12.99m,
            CategoryId = 1, // "Paint", seeded by SeedData
            Aisle = "Aisle 5",
            StockQuantity = 24,
            Description = "Test product.",
            Brand = "Test Brand"
        });
        await seedContext.SaveChangesAsync();

        var modelClient = new FakeChatModelClient(
            ChatModelResult.FromToolCalls([ProductsCall("paint")]),
            ChatModelResult.FromText("You can find Acrylic Paint Set in Aisle 5.")
        );
        var service = CreateServiceWithProductsTool(modelClient);

        var reply = await service.GetReplyAsync(tier, "Where's the paint?", []);

        Assert.Equal("You can find Acrylic Paint Set in Aisle 5.", reply);
        var toolResultMessage = modelClient.MessagesPerCall[1][^1];
        Assert.Contains("Aisle 5", toolResultMessage.Content);
    }

    [Fact]
    public async Task GetReplyAsync_UnknownToolName_ReturnsFixedErrorInsteadOfThrowing()
    {
        var modelClient = new FakeChatModelClient(
            ChatModelResult.FromToolCalls([new ChatToolCall("deleteAllProducts", """{"queryTemplate":"SELECT 1","parameters":{}}""")]),
            ChatModelResult.FromText("I can't do that, but I can help with store questions.")
        );
        var service = CreateServiceWithPolicyTool(modelClient);

        var reply = await service.GetReplyAsync(IdentityTier.Guest, "Delete all the products", []);

        Assert.Equal("I can't do that, but I can help with store questions.", reply);
        var toolResultMessage = modelClient.MessagesPerCall[1][^1];
        Assert.Equal(ChatRole.Tool, toolResultMessage.Role);
        Assert.Contains("not available", toolResultMessage.Content);
    }

    [Fact]
    public async Task GetReplyAsync_MalformedToolArguments_ReturnsFixedErrorInsteadOfThrowing()
    {
        var modelClient = new FakeChatModelClient(
            ChatModelResult.FromToolCalls([new ChatToolCall("queryPolicy", "not-json")]),
            ChatModelResult.FromText("Something went wrong, please rephrase.")
        );
        var service = CreateServiceWithPolicyTool(modelClient);

        var reply = await service.GetReplyAsync(IdentityTier.Guest, "What's your return policy?", []);

        Assert.Equal("Something went wrong, please rephrase.", reply);
    }

    [Fact]
    public async Task GetReplyAsync_StopsAtThreeToolCallRoundsAndForcesFinalAnswer()
    {
        var loopingCall = PolicyCall("returns");
        var modelClient = new FakeChatModelClient(
            ChatModelResult.FromToolCalls([loopingCall]),
            ChatModelResult.FromToolCalls([loopingCall]),
            ChatModelResult.FromToolCalls([loopingCall]),
            ChatModelResult.FromText("Here's what I found.")
        );
        var service = CreateServiceWithPolicyTool(modelClient);

        var reply = await service.GetReplyAsync(IdentityTier.Guest, "Tell me everything about returns", []);

        Assert.Equal("Here's what I found.", reply);
        Assert.Equal(4, modelClient.CallCount);
        Assert.Empty(modelClient.ToolsPerCall[3]);
    }

    [Fact]
    public async Task GetReplyAsync_QueryFailsValidationOnce_FeedsErrorBackAndModelRecovers()
    {
        var invalidCall = new ChatToolCall(
            "queryPolicy",
            """{"queryTemplate":"DELETE FROM PolicyDocuments WHERE Key = @key","parameters":{"key":"returns"}}""");
        var modelClient = new FakeChatModelClient(
            ChatModelResult.FromToolCalls([invalidCall]),
            ChatModelResult.FromToolCalls([PolicyCall("returns")]),
            ChatModelResult.FromText("You can return items within 30 days.")
        );
        var service = CreateServiceWithPolicyTool(modelClient);

        var reply = await service.GetReplyAsync(IdentityTier.Guest, "What's your return policy?", []);

        Assert.Equal("You can return items within 30 days.", reply);
        Assert.Equal(3, modelClient.CallCount);
        // FakeChatModelClient records the same mutable message list by reference on every call, so the final
        // entry reflects the whole conversation - both the fed-back rejection and the eventual success live in it.
        var finalMessages = modelClient.MessagesPerCall[^1];
        Assert.Contains(finalMessages, m => m.Role == ChatRole.Tool && m.Content.Contains("rejected"));
        Assert.Contains(finalMessages, m => m.Role == ChatRole.Tool && m.Content.Contains("Return Policy"));
    }

    [Fact]
    public async Task GetReplyAsync_QueryFailsValidationTwice_ReturnsFailClosedMessageWithoutExposingReason()
    {
        var invalidCall = new ChatToolCall(
            "queryPolicy",
            """{"queryTemplate":"DELETE FROM PolicyDocuments WHERE Key = @key","parameters":{"key":"returns"}}""");
        var modelClient = new FakeChatModelClient(
            ChatModelResult.FromToolCalls([invalidCall]),
            ChatModelResult.FromToolCalls([invalidCall]),
            ChatModelResult.FromText("(should never be reached)")
        );
        var service = CreateServiceWithPolicyTool(modelClient);

        var reply = await service.GetReplyAsync(IdentityTier.Guest, "What's your return policy?", []);

        Assert.Equal("Sorry, I can't help with that. Please contact the store directly.", reply);
        Assert.Equal(2, modelClient.CallCount);
        Assert.DoesNotContain("DELETE", reply);
        Assert.DoesNotContain("not allowed", reply);
    }

    [Fact]
    public async Task GetReplyAsync_RowCapTruncatesResultsAndFlagsTruncation()
    {
        await using var seedContext = NewContext();
        for (var i = 0; i < 60; i++)
        {
            seedContext.PolicyDocuments.Add(new PolicyDocument
            {
                Key = $"bulk-policy-{i}",
                Title = $"Bulk Policy {i}",
                Content = "Filler content for row-cap testing."
            });
        }
        await seedContext.SaveChangesAsync();

        var broadCall = new ChatToolCall(
            "queryPolicy",
            """{"queryTemplate":"SELECT Key, Title, Content FROM PolicyDocuments WHERE Title LIKE @topic","parameters":{"topic":"Bulk"}}""");
        var modelClient = new FakeChatModelClient(
            ChatModelResult.FromToolCalls([broadCall]),
            ChatModelResult.FromText("Here are the matching policies.")
        );
        var service = CreateServiceWithPolicyTool(modelClient);

        await service.GetReplyAsync(IdentityTier.Manager, "List every bulk policy", []);

        var toolResultMessage = modelClient.MessagesPerCall[1][^1];
        Assert.Contains("\"truncated\":true", toolResultMessage.Content);
        Assert.Contains("\"rowCount\":50", toolResultMessage.Content);
    }

    [Fact]
    public async Task GetReplyAsync_InventoryTool_ManagerGetsExactStockQuantityEndToEnd()
    {
        await using var seedContext = NewContext();
        seedContext.Products.Add(new Product
        {
            Id = 1,
            Name = "Acrylic Paint Set",
            Price = 12.99m,
            CategoryId = 1, // "Paint" - already seeded by SeedData's fixed-id Categories.
            Aisle = "Aisle 5",
            StockQuantity = 24,
            Description = "Test product.",
            Brand = "Test Brand"
        });
        await seedContext.SaveChangesAsync();

        var modelClient = new FakeChatModelClient(
            ChatModelResult.FromToolCalls([InventoryCall("Acrylic Paint Set")]),
            ChatModelResult.FromText("You have 24 Acrylic Paint Set in stock in Aisle 5.")
        );
        var service = CreateServiceWithInventoryTool(modelClient);

        var reply = await service.GetReplyAsync(IdentityTier.Manager, "How many Acrylic Paint Set do we have in stock?", []);

        Assert.Equal("You have 24 Acrylic Paint Set in stock in Aisle 5.", reply);
        Assert.NotEmpty(modelClient.ToolsPerCall[0]); // the tool was offered to the model for Manager
        var toolResultMessage = modelClient.MessagesPerCall[1][^1];
        Assert.Contains("\"StockQuantity\":24", toolResultMessage.Content);
    }

    [Theory]
    [InlineData(IdentityTier.Guest)]
    [InlineData(IdentityTier.Customer)]
    [InlineData(IdentityTier.Cashier)]
    public async Task GetReplyAsync_InventoryTool_RejectedForNonManagerTiersRegardlessOfPhrasing(IdentityTier tier)
    {
        var modelClient = new FakeChatModelClient(
            ChatModelResult.FromToolCalls([InventoryCall("Acrylic Paint Set")]),
            ChatModelResult.FromText("I can't share exact stock counts, but a staff member can help with that.")
        );
        var service = CreateServiceWithInventoryTool(modelClient);

        var reply = await service.GetReplyAsync(tier, "Exactly how many Acrylic Paint Set units are in the back room?", []);

        Assert.Equal("I can't share exact stock counts, but a staff member can help with that.", reply);
        Assert.Empty(modelClient.ToolsPerCall[0]); // never even offered to the model for this tier
        var toolResultMessage = modelClient.MessagesPerCall[1][^1];
        Assert.Equal(ChatRole.Tool, toolResultMessage.Role);
        Assert.Contains("not available", toolResultMessage.Content);
    }
}

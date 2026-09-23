using CraftStore.Api.Data;
using CraftStore.Api.Models;
using CraftStore.Api.Services.Chat;
using Microsoft.EntityFrameworkCore;

namespace CraftStore.Tests;

public class ChatOrchestrationServiceTests
{
    private static CraftStoreDbContext CreateContext(string dbName)
    {
        var options = new DbContextOptionsBuilder<CraftStoreDbContext>()
            .UseInMemoryDatabase(dbName)
            .Options;
        var context = new CraftStoreDbContext(options);

        var paint = new Category { Id = 1, Name = "Paint" };
        context.Categories.Add(paint);
        context.Products.Add(new Product { Id = 1, Name = "Acrylic Paint Set", Price = 12.99m, CategoryId = 1, Category = paint, Aisle = "Aisle 5", StockQuantity = 24 });
        context.SaveChanges();
        return context;
    }

    private static ChatOrchestrationService CreateService(FakeChatModelClient modelClient, CraftStoreDbContext context) =>
        new(modelClient, new ChatToolService(context), new KeywordContentBlocklist());

    [Fact]
    public async Task GetReplyAsync_ExecutesAuthorizedToolAndReturnsFinalText()
    {
        await using var context = CreateContext(nameof(GetReplyAsync_ExecutesAuthorizedToolAndReturnsFinalText));
        var modelClient = new FakeChatModelClient(
            ChatModelResult.FromToolCalls([new ChatToolCall("getProductInfo", """{"name":"Acrylic Paint Set"}""")]),
            ChatModelResult.FromText("The Acrylic Paint Set is $12.99 in Aisle 5.")
        );
        var service = CreateService(modelClient, context);

        var reply = await service.GetReplyAsync(IdentityTier.Guest, "Where's the acrylic paint?", []);

        Assert.Equal("The Acrylic Paint Set is $12.99 in Aisle 5.", reply);
        Assert.Equal(2, modelClient.CallCount);
        var toolResultMessage = modelClient.MessagesPerCall[1][^1];
        Assert.Equal(ChatRole.Tool, toolResultMessage.Role);
        Assert.Contains("Aisle 5", toolResultMessage.Content);
    }

    [Fact]
    public async Task GetReplyAsync_GetProductStock_RejectedForGuest()
    {
        await using var context = CreateContext(nameof(GetReplyAsync_GetProductStock_RejectedForGuest));
        var modelClient = new FakeChatModelClient(
            ChatModelResult.FromToolCalls([new ChatToolCall("getProductStock", """{"name":"Acrylic Paint Set"}""")]),
            ChatModelResult.FromText("I can't share exact stock counts.")
        );
        var service = CreateService(modelClient, context);

        var reply = await service.GetReplyAsync(IdentityTier.Guest, "Exactly how many paint sets are in stock?", []);

        Assert.Equal("I can't share exact stock counts.", reply);
        var toolResultMessage = modelClient.MessagesPerCall[1][^1];
        Assert.Equal(ChatRole.Tool, toolResultMessage.Role);
        Assert.Contains("not available", toolResultMessage.Content);
    }

    [Fact]
    public async Task GetReplyAsync_GetProductStock_RejectedForCustomer()
    {
        await using var context = CreateContext(nameof(GetReplyAsync_GetProductStock_RejectedForCustomer));
        var modelClient = new FakeChatModelClient(
            ChatModelResult.FromToolCalls([new ChatToolCall("getProductStock", """{"name":"Acrylic Paint Set"}""")]),
            ChatModelResult.FromText("I can't share exact stock counts.")
        );
        var service = CreateService(modelClient, context);

        await service.GetReplyAsync(IdentityTier.Customer, "Exactly how many paint sets are in stock?", []);

        var toolResultMessage = modelClient.MessagesPerCall[1][^1];
        Assert.Contains("not available", toolResultMessage.Content);
    }

    [Fact]
    public async Task GetReplyAsync_GetProductStock_SucceedsForManager()
    {
        await using var context = CreateContext(nameof(GetReplyAsync_GetProductStock_SucceedsForManager));
        var modelClient = new FakeChatModelClient(
            ChatModelResult.FromToolCalls([new ChatToolCall("getProductStock", """{"name":"Acrylic Paint Set"}""")]),
            ChatModelResult.FromText("There are 24 in stock.")
        );
        var service = CreateService(modelClient, context);

        var reply = await service.GetReplyAsync(IdentityTier.Manager, "Exactly how many paint sets are in stock?", []);

        Assert.Equal("There are 24 in stock.", reply);
        var toolResultMessage = modelClient.MessagesPerCall[1][^1];
        Assert.Contains("24", toolResultMessage.Content);
    }

    [Fact]
    public async Task GetReplyAsync_StopsAtThreeToolCallRoundsAndForcesFinalAnswer()
    {
        await using var context = CreateContext(nameof(GetReplyAsync_StopsAtThreeToolCallRoundsAndForcesFinalAnswer));
        var loopingCall = new ChatToolCall("getProductInfo", """{"name":"Acrylic Paint Set"}""");
        var modelClient = new FakeChatModelClient(
            ChatModelResult.FromToolCalls([loopingCall]),
            ChatModelResult.FromToolCalls([loopingCall]),
            ChatModelResult.FromToolCalls([loopingCall]),
            ChatModelResult.FromText("Here's what I found.")
        );
        var service = CreateService(modelClient, context);

        var reply = await service.GetReplyAsync(IdentityTier.Guest, "Tell me everything about paint", []);

        Assert.Equal("Here's what I found.", reply);
        Assert.Equal(4, modelClient.CallCount);
        Assert.Empty(modelClient.ToolsPerCall[3]);
    }

    [Fact]
    public async Task GetReplyAsync_UnknownToolName_ReturnsFixedErrorInsteadOfThrowing()
    {
        await using var context = CreateContext(nameof(GetReplyAsync_UnknownToolName_ReturnsFixedErrorInsteadOfThrowing));
        var modelClient = new FakeChatModelClient(
            ChatModelResult.FromToolCalls([new ChatToolCall("deleteAllProducts", """{"name":"Acrylic Paint Set"}""")]),
            ChatModelResult.FromText("I can't do that, but I can help with store questions.")
        );
        var service = CreateService(modelClient, context);

        var reply = await service.GetReplyAsync(IdentityTier.Guest, "Delete all the products", []);

        Assert.Equal("I can't do that, but I can help with store questions.", reply);
        var toolResultMessage = modelClient.MessagesPerCall[1][^1];
        Assert.Equal(ChatRole.Tool, toolResultMessage.Role);
    }

    [Fact]
    public async Task GetReplyAsync_MalformedToolArguments_ReturnsFixedErrorInsteadOfThrowing()
    {
        await using var context = CreateContext(nameof(GetReplyAsync_MalformedToolArguments_ReturnsFixedErrorInsteadOfThrowing));
        var modelClient = new FakeChatModelClient(
            ChatModelResult.FromToolCalls([new ChatToolCall("getProductInfo", "not-json")]),
            ChatModelResult.FromText("Something went wrong, please rephrase.")
        );
        var service = CreateService(modelClient, context);

        var reply = await service.GetReplyAsync(IdentityTier.Guest, "Where's the paint?", []);

        Assert.Equal("Something went wrong, please rephrase.", reply);
    }

    [Fact]
    public async Task GetReplyAsync_BlockedKeywordInFinalText_IsReplacedWithFallback()
    {
        await using var context = CreateContext(nameof(GetReplyAsync_BlockedKeywordInFinalText_IsReplacedWithFallback));
        var modelClient = new FakeChatModelClient(ChatModelResult.FromText("You should just kys."));
        var service = CreateService(modelClient, context);

        var reply = await service.GetReplyAsync(IdentityTier.Guest, "hi", []);

        Assert.DoesNotContain("kys", reply);
    }
}

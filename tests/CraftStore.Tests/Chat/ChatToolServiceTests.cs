using System.Text.Json;
using CraftStore.Web.Data;
using CraftStore.Web.Models;
using CraftStore.Web.Services.Chat;
using Microsoft.EntityFrameworkCore;
using CraftStore.Web.Services.Chat.Tools;

namespace CraftStore.Tests;

public class ChatToolServiceTests
{
    private static CraftStoreDbContext CreateContext(string dbName)
    {
        var options = new DbContextOptionsBuilder<CraftStoreDbContext>()
            .UseInMemoryDatabase(dbName)
            .Options;
        var context = new CraftStoreDbContext(options);

        var paint = new Category { Id = 1, Name = "Paint" };
        context.Categories.Add(paint);
        context.Products.Add(new Product { Id = 1, Name = "Acrylic Paint Set", Price = 12.99m, CategoryId = 1, Category = paint, Aisle = "Aisle 5", StockQuantity = 24, Description = "Test product.", Brand = "Test Brand" });

        context.PolicyDocuments.AddRange(
            new PolicyDocument { Id = 1, Key = "returns", Title = "Return Policy", Content = "Returns accepted within 30 days." },
            new PolicyDocument { Id = 2, Key = "exchanges", Title = "Exchange Policy", Content = "Exchanges accepted within 30 days." }
        );

        context.SaveChanges();
        return context;
    }

    [Fact]
    public async Task GetProductInfo_ExistingProduct_ReturnsPriceAisleAndStockStatus()
    {
        await using var context = CreateContext(nameof(GetProductInfo_ExistingProduct_ReturnsPriceAisleAndStockStatus));
        var service = new ChatToolService(context);

        var result = await service.GetProductInfoAsync("Acrylic Paint Set");

        Assert.True(result.Success);
        using var json = JsonDocument.Parse(result.Content);
        Assert.Equal("Aisle 5", json.RootElement.GetProperty("aisle").GetString());
        Assert.True(json.RootElement.GetProperty("inStock").GetBoolean());
        Assert.False(json.RootElement.TryGetProperty("stockQuantity", out _));
    }

    [Fact]
    public async Task GetProductInfo_UnknownProduct_ReturnsNotFound()
    {
        await using var context = CreateContext(nameof(GetProductInfo_UnknownProduct_ReturnsNotFound));
        var service = new ChatToolService(context);

        var result = await service.GetProductInfoAsync("Nonexistent Widget");

        Assert.False(result.Success);
    }

    [Fact]
    public async Task GetProductStock_ExistingProduct_IncludesExactQuantity()
    {
        await using var context = CreateContext(nameof(GetProductStock_ExistingProduct_IncludesExactQuantity));
        var service = new ChatToolService(context);

        var result = await service.GetProductStockAsync("Acrylic Paint Set");

        Assert.True(result.Success);
        using var json = JsonDocument.Parse(result.Content);
        Assert.Equal(24, json.RootElement.GetProperty("stockQuantity").GetInt32());
    }

    [Fact]
    public async Task GetReturnPolicy_MatchesByKey()
    {
        await using var context = CreateContext(nameof(GetReturnPolicy_MatchesByKey));
        var service = new ChatToolService(context);

        var result = await service.GetReturnPolicyAsync("returns");

        Assert.True(result.Success);
        using var json = JsonDocument.Parse(result.Content);
        Assert.Equal("Return Policy", json.RootElement.GetProperty("title").GetString());
    }

    [Fact]
    public async Task GetProductInfo_IsCaseInsensitiveAndAllowsPartialMatch()
    {
        await using var context = CreateContext(nameof(GetProductInfo_IsCaseInsensitiveAndAllowsPartialMatch));
        var service = new ChatToolService(context);

        var result = await service.GetProductInfoAsync("acrylic paint");

        Assert.True(result.Success);
    }
}

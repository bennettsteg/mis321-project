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

        context.SaveChanges();
        return context;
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
}

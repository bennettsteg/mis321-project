using CraftStore.Web.Data;
using Microsoft.EntityFrameworkCore;

namespace CraftStore.Web.Services.Chat.Tools;

public class ChatToolService(CraftStoreDbContext context) : IChatToolService
{
    public async Task<ChatToolResult> GetProductInfoAsync(string name)
    {
        var product = await FindProductAsync(name);
        if (product is null)
            return ChatToolResult.NotFound($"No product matching \"{name}\" was found in the catalog.");

        return ChatToolResult.Ok(new
        {
            product.Name,
            product.Price,
            product.Aisle,
            product.InStock
        });
    }

    public async Task<ChatToolResult> GetProductStockAsync(string name)
    {
        var product = await FindProductAsync(name);
        if (product is null)
            return ChatToolResult.NotFound($"No product matching \"{name}\" was found in the catalog.");

        return ChatToolResult.Ok(new
        {
            product.Name,
            product.Price,
            product.Aisle,
            product.InStock,
            product.StockQuantity
        });
    }

    private async Task<Models.Product?> FindProductAsync(string name)
    {
        var trimmed = name.Trim();
        var normalized = trimmed.ToLower();

        return await context.Products.Include(p => p.Category).FirstOrDefaultAsync(p => p.Name.ToLower() == normalized)
            ?? (await context.Products.Include(p => p.Category).ToListAsync())
                .FirstOrDefault(p => p.Name.Contains(trimmed, StringComparison.OrdinalIgnoreCase));
    }
}

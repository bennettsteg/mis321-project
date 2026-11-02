using CraftStore.Web.Contracts;
using CraftStore.Web.Data;
using CraftStore.Web.Services.Media;
using Microsoft.EntityFrameworkCore;

namespace CraftStore.Web.Services;

public class ProductCatalogService(CraftStoreDbContext context, IProductImageStore imageStore) : IProductCatalogService
{
    public async Task<ProductSearchResult> GetProductsAsync(ProductFilter filter)
    {
        var query = context.Products.AsQueryable();

        if (filter.CategoryId is int categoryId)
            query = query.Where(p => p.CategoryId == categoryId);

        if (filter.MinPrice is decimal minPrice)
            query = query.Where(p => p.Price >= minPrice);

        if (filter.MaxPrice is decimal maxPrice)
            query = query.Where(p => p.Price <= maxPrice);

        if (filter.InStockOnly)
            query = query.Where(p => p.StockQuantity > 0);

        if (!string.IsNullOrWhiteSpace(filter.SearchText))
        {
            var searchText = filter.SearchText.Trim().ToLowerInvariant();
            query = query.Where(p =>
                p.Name.ToLower().Contains(searchText) ||
                p.Brand.ToLower().Contains(searchText) ||
                p.Description.ToLower().Contains(searchText) ||
                p.Category!.Name.ToLower().Contains(searchText));
        }

        var totalCount = await query.CountAsync();

        query = filter.Sort switch
        {
            ProductSortOption.PriceLowToHigh => query.OrderBy(p => p.Price).ThenBy(p => p.Id),
            ProductSortOption.PriceHighToLow => query.OrderByDescending(p => p.Price).ThenBy(p => p.Id),
            ProductSortOption.NameAToZ => query.OrderBy(p => p.Name).ThenBy(p => p.Id),
            _ => query.OrderByDescending(p => p.Featured).ThenBy(p => p.Id)
        };

        var page = Paging.ClampPage(filter.Page, totalCount);
        var skip = (page - 1) * Paging.PageSize;

        var products = await query
            .Skip(skip)
            .Take(Paging.PageSize)
            .Select(p => new { p.Id, p.Name, p.Price, CategoryName = p.Category!.Name, p.Aisle, InStock = p.StockQuantity > 0 })
            .ToListAsync();

        var productIds = products.Select(p => p.Id).ToList();
        var primaryImageKeysByProductId = await context.ProductImages
            .Where(i => i.IsPrimary && productIds.Contains(i.ProductId))
            .ToDictionaryAsync(i => i.ProductId, i => i.StorageKey);

        var items = products
            .Select(p => new ProductDto(
                p.Id,
                p.Name,
                p.Price,
                p.CategoryName,
                p.Aisle,
                p.InStock,
                primaryImageKeysByProductId.TryGetValue(p.Id, out var storageKey) ? imageStore.GetUrl(storageKey) : null))
            .ToList();

        return new ProductSearchResult(items, totalCount);
    }

    public async Task<IReadOnlyList<CategoryDto>> GetCategoriesAsync()
    {
        return await context.Categories
            .OrderBy(c => c.Name)
            .Select(c => new CategoryDto(c.Id, c.Name))
            .ToListAsync();
    }

    public async Task<ProductDetailDto?> GetProductByIdAsync(int id)
    {
        var product = await context.Products
            .Where(p => p.Id == id)
            .Select(p => new
            {
                p.Id,
                p.Name,
                p.Brand,
                p.Price,
                p.Description,
                p.CategoryId,
                CategoryName = p.Category!.Name,
                p.Aisle,
                p.StockQuantity
            })
            .SingleOrDefaultAsync();

        if (product is null)
            return null;

        var images = await context.ProductImages
            .Where(i => i.ProductId == id)
            .OrderForGallery()
            .Select(i => new ProductImageDto(imageStore.GetUrl(i.StorageKey), i.AltText))
            .ToListAsync();

        return new ProductDetailDto(
            product.Id,
            product.Name,
            product.Brand,
            product.Price,
            product.Description,
            product.CategoryId,
            product.CategoryName,
            product.Aisle,
            product.StockQuantity > 0,
            product.StockQuantity,
            images);
    }
}

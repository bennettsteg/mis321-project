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

        var primaryImageUrlsByProductId = await GetPrimaryImageUrlsByProductIdAsync(products.Select(p => p.Id));

        var items = products
            .Select(p => new ProductDto(
                p.Id,
                p.Name,
                p.Price,
                p.CategoryName,
                p.Aisle,
                p.InStock,
                primaryImageUrlsByProductId.GetValueOrDefault(p.Id)))
            .ToList();

        return new ProductSearchResult(items, totalCount);
    }

    public async Task<IReadOnlyList<CategoryDto>> GetCategoriesAsync()
    {
        var categories = await context.Categories
            .OrderBy(c => c.Name)
            .Select(c => new { c.Id, c.Name })
            .ToListAsync();

        // The Landing Page's "Shop by category" cover picture (ticket #20): the Primary Image of each Category's
        // lowest-Id Product. No new Category column - computed here rather than via a parallel lookup method.
        var firstProductIdByCategoryId = await context.Products
            .GroupBy(p => p.CategoryId)
            .Select(g => new { CategoryId = g.Key, FirstProductId = g.Min(p => p.Id) })
            .ToDictionaryAsync(x => x.CategoryId, x => x.FirstProductId);

        var primaryImageUrlsByProductId = await GetPrimaryImageUrlsByProductIdAsync(firstProductIdByCategoryId.Values);

        return categories
            .Select(c => new CategoryDto(
                c.Id,
                c.Name,
                firstProductIdByCategoryId.TryGetValue(c.Id, out var firstProductId)
                    ? primaryImageUrlsByProductId.GetValueOrDefault(firstProductId)
                    : null))
            .ToList();
    }

    public async Task<IReadOnlyList<ProductDto>> GetFeaturedProductsAsync()
    {
        var products = await context.Products
            .Where(p => p.Featured)
            .OrderBy(p => p.Id)
            .Select(p => new { p.Id, p.Name, p.Price, CategoryName = p.Category!.Name, p.Aisle, InStock = p.StockQuantity > 0 })
            .ToListAsync();

        var primaryImageUrlsByProductId = await GetPrimaryImageUrlsByProductIdAsync(products.Select(p => p.Id));

        return products
            .Select(p => new ProductDto(
                p.Id,
                p.Name,
                p.Price,
                p.CategoryName,
                p.Aisle,
                p.InStock,
                primaryImageUrlsByProductId.GetValueOrDefault(p.Id)))
            .ToList();
    }

    /// <summary>Primary Image URL (see GLOSSARY.md) for each given Product id that has one; Products without a
    /// Primary Image are simply absent from the result, so callers should fall back to a placeholder tile.</summary>
    private async Task<Dictionary<int, string>> GetPrimaryImageUrlsByProductIdAsync(IEnumerable<int> productIds)
    {
        var ids = productIds.ToList();
        var primaryImageKeysByProductId = await context.ProductImages
            .Where(i => i.IsPrimary && ids.Contains(i.ProductId))
            .ToDictionaryAsync(i => i.ProductId, i => i.StorageKey);

        return primaryImageKeysByProductId.ToDictionary(kvp => kvp.Key, kvp => imageStore.GetUrl(kvp.Value));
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

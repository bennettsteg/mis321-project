using CraftStore.Web.Contracts;
using CraftStore.Web.Data;
using CraftStore.Web.Models;
using CraftStore.Web.Services;
using Microsoft.EntityFrameworkCore;

namespace CraftStore.Tests;

public class ProductCatalogServiceTests
{
    private static CraftStoreDbContext CreateContext(string dbName)
    {
        var options = new DbContextOptionsBuilder<CraftStoreDbContext>()
            .UseInMemoryDatabase(dbName)
            .Options;
        var context = new CraftStoreDbContext(options);

        var paint = new Category { Id = 1, Name = "Paint" };
        var yarn = new Category { Id = 2, Name = "Yarn" };
        context.Categories.AddRange(paint, yarn);

        context.Products.AddRange(
            new Product { Id = 1, Name = "Acrylic Paint Set", Price = 12.99m, CategoryId = 1, Category = paint, Aisle = "Aisle 5", StockQuantity = 10, Description = "Test product.", Brand = "Test Brand" },
            new Product { Id = 2, Name = "Watercolor Tubes", Price = 24.50m, CategoryId = 1, Category = paint, Aisle = "Aisle 5", StockQuantity = 0, Description = "Test product.", Brand = "Test Brand" },
            new Product { Id = 3, Name = "Wool Yarn Skein", Price = 6.00m, CategoryId = 2, Category = yarn, Aisle = "Aisle 2", StockQuantity = 40, Description = "Test product.", Brand = "Test Brand" },
            new Product { Id = 4, Name = "Cotton Yarn Skein", Price = 8.25m, CategoryId = 2, Category = yarn, Aisle = "Aisle 2", StockQuantity = 15, Description = "Test product.", Brand = "Test Brand" }
        );
        context.SaveChanges();
        return context;
    }

    [Fact]
    public async Task GetProducts_WithNoFilters_ReturnsAllProducts()
    {
        await using var context = CreateContext(nameof(GetProducts_WithNoFilters_ReturnsAllProducts));
        var service = new ProductCatalogService(context, new FakeProductImageStore());

        var result = await service.GetProductsAsync(new ProductFilter());

        Assert.Equal(4, result.Count);
    }

    [Fact]
    public async Task GetProducts_FilteredByCategory_ReturnsOnlyThatCategory()
    {
        await using var context = CreateContext(nameof(GetProducts_FilteredByCategory_ReturnsOnlyThatCategory));
        var service = new ProductCatalogService(context, new FakeProductImageStore());

        var result = await service.GetProductsAsync(new ProductFilter { CategoryId = 2 });

        Assert.Equal(2, result.Count);
        Assert.All(result, p => Assert.Equal("Yarn", p.CategoryName));
    }

    [Fact]
    public async Task GetProducts_FilteredByPriceRange_ReturnsProductsWithinRange()
    {
        await using var context = CreateContext(nameof(GetProducts_FilteredByPriceRange_ReturnsProductsWithinRange));
        var service = new ProductCatalogService(context, new FakeProductImageStore());

        var result = await service.GetProductsAsync(new ProductFilter { MinPrice = 7m, MaxPrice = 20m });

        Assert.Equal(new[] { "Acrylic Paint Set", "Cotton Yarn Skein" }, result.Select(p => p.Name).OrderBy(n => n));
    }

    [Fact]
    public async Task GetProducts_InStockOnly_ExcludesZeroStockProducts()
    {
        await using var context = CreateContext(nameof(GetProducts_InStockOnly_ExcludesZeroStockProducts));
        var service = new ProductCatalogService(context, new FakeProductImageStore());

        var result = await service.GetProductsAsync(new ProductFilter { InStockOnly = true });

        Assert.Equal(3, result.Count);
        Assert.DoesNotContain(result, p => p.Name == "Watercolor Tubes");
    }

    [Fact]
    public async Task GetProducts_CombinedFilters_AreAllApplied()
    {
        await using var context = CreateContext(nameof(GetProducts_CombinedFilters_AreAllApplied));
        var service = new ProductCatalogService(context, new FakeProductImageStore());

        var result = await service.GetProductsAsync(new ProductFilter
        {
            CategoryId = 1,
            InStockOnly = true,
            MaxPrice = 50m
        });

        var product = Assert.Single(result);
        Assert.Equal("Acrylic Paint Set", product.Name);
    }

    [Fact]
    public async Task GetProducts_IncludesAisleForLocationLookup()
    {
        await using var context = CreateContext(nameof(GetProducts_IncludesAisleForLocationLookup));
        var service = new ProductCatalogService(context, new FakeProductImageStore());

        var result = await service.GetProductsAsync(new ProductFilter());

        Assert.All(result, p => Assert.False(string.IsNullOrWhiteSpace(p.Aisle)));
    }

    [Fact]
    public async Task GetProducts_ProductWithNoImages_HasANullPrimaryImageUrl()
    {
        await using var context = CreateContext(nameof(GetProducts_ProductWithNoImages_HasANullPrimaryImageUrl));
        var service = new ProductCatalogService(context, new FakeProductImageStore());

        var result = await service.GetProductsAsync(new ProductFilter { CategoryId = 1 });

        Assert.All(result, p => Assert.Null(p.PrimaryImageUrl));
    }

    [Fact]
    public async Task GetProducts_ProductWithAPrimaryImage_ExposesItsUrl()
    {
        await using var context = CreateContext(nameof(GetProducts_ProductWithAPrimaryImage_ExposesItsUrl));
        var imageStore = new FakeProductImageStore();
        var key = await imageStore.SaveAsync(new MemoryStream([1, 2, 3]), ".svg");
        context.ProductImages.Add(new ProductImage
        {
            ProductId = 1,
            StorageKey = key,
            IsPrimary = true,
            SortOrder = 0,
            AltText = "Acrylic Paint Set",
            Width = 600,
            Height = 600
        });
        context.ProductImages.Add(new ProductImage
        {
            ProductId = 1,
            StorageKey = "not-primary.svg",
            IsPrimary = false,
            SortOrder = 1,
            AltText = "Acrylic Paint Set (view 2)",
            Width = 600,
            Height = 600
        });
        await context.SaveChangesAsync();
        var service = new ProductCatalogService(context, imageStore);

        var result = await service.GetProductsAsync(new ProductFilter());

        var product = result.Single(p => p.Id == 1);
        Assert.Equal(imageStore.GetUrl(key), product.PrimaryImageUrl);
    }
}

using CraftStore.Web.Data;
using CraftStore.Web.Models;
using CraftStore.Web.Services;
using Microsoft.EntityFrameworkCore;

namespace CraftStore.Tests;

public class CategoryServiceTests
{
    [Fact]
    public async Task GetCategories_ReturnsAllCategoriesOrderedByName()
    {
        var options = new DbContextOptionsBuilder<CraftStoreDbContext>()
            .UseInMemoryDatabase(nameof(GetCategories_ReturnsAllCategoriesOrderedByName))
            .Options;
        await using var context = new CraftStoreDbContext(options);
        context.Categories.AddRange(
            new Category { Id = 1, Name = "Yarn" },
            new Category { Id = 2, Name = "Beads" }
        );
        await context.SaveChangesAsync();

        var service = new ProductCatalogService(context, new FakeProductImageStore());
        var result = await service.GetCategoriesAsync();

        Assert.Equal(new[] { "Beads", "Yarn" }, result.Select(c => c.Name));
    }

    [Fact]
    public async Task GetCategories_WithNoProducts_HasANullCoverImageUrl()
    {
        var options = new DbContextOptionsBuilder<CraftStoreDbContext>()
            .UseInMemoryDatabase(nameof(GetCategories_WithNoProducts_HasANullCoverImageUrl))
            .Options;
        await using var context = new CraftStoreDbContext(options);
        context.Categories.Add(new Category { Id = 1, Name = "Yarn" });
        await context.SaveChangesAsync();

        var service = new ProductCatalogService(context, new FakeProductImageStore());
        var result = await service.GetCategoriesAsync();

        var category = Assert.Single(result);
        Assert.Null(category.CoverImageUrl);
    }

    [Fact]
    public async Task GetCategories_WhoseLowestIdProductHasNoPrimaryImage_HasANullCoverImageUrl()
    {
        var options = new DbContextOptionsBuilder<CraftStoreDbContext>()
            .UseInMemoryDatabase(nameof(GetCategories_WhoseLowestIdProductHasNoPrimaryImage_HasANullCoverImageUrl))
            .Options;
        await using var context = new CraftStoreDbContext(options);
        var yarn = new Category { Id = 1, Name = "Yarn" };
        context.Categories.Add(yarn);
        context.Products.Add(new Product
        {
            Id = 1, Name = "Wool Skein", Price = 6.00m, CategoryId = 1, Category = yarn,
            Aisle = "Aisle 2", StockQuantity = 40, Description = "d", Brand = "b"
        });
        await context.SaveChangesAsync();

        var service = new ProductCatalogService(context, new FakeProductImageStore());
        var result = await service.GetCategoriesAsync();

        var category = Assert.Single(result);
        Assert.Null(category.CoverImageUrl);
    }

    [Fact]
    public async Task GetCategories_UsesThePrimaryImageOfTheLowestIdProductInEachCategory()
    {
        var options = new DbContextOptionsBuilder<CraftStoreDbContext>()
            .UseInMemoryDatabase(nameof(GetCategories_UsesThePrimaryImageOfTheLowestIdProductInEachCategory))
            .Options;
        await using var context = new CraftStoreDbContext(options);
        var yarn = new Category { Id = 1, Name = "Yarn" };
        context.Categories.Add(yarn);
        context.Products.AddRange(
            // Id 2 is NOT the lowest Id in the Category, so its (otherwise eligible) primary image must be ignored.
            new Product { Id = 2, Name = "Cotton Skein", Price = 8.25m, CategoryId = 1, Category = yarn, Aisle = "Aisle 2", StockQuantity = 15, Description = "d", Brand = "b" },
            new Product { Id = 1, Name = "Wool Skein", Price = 6.00m, CategoryId = 1, Category = yarn, Aisle = "Aisle 2", StockQuantity = 40, Description = "d", Brand = "b" }
        );
        var imageStore = new FakeProductImageStore();
        var wrongKey = await imageStore.SaveAsync(new MemoryStream([9]), ".svg");
        var rightKey = await imageStore.SaveAsync(new MemoryStream([1]), ".svg");
        context.ProductImages.Add(new ProductImage { ProductId = 2, StorageKey = wrongKey, IsPrimary = true, SortOrder = 0, AltText = "Cotton Skein", Width = 600, Height = 600 });
        context.ProductImages.Add(new ProductImage { ProductId = 1, StorageKey = rightKey, IsPrimary = true, SortOrder = 0, AltText = "Wool Skein", Width = 600, Height = 600 });
        await context.SaveChangesAsync();

        var service = new ProductCatalogService(context, imageStore);
        var result = await service.GetCategoriesAsync();

        var category = Assert.Single(result);
        Assert.Equal(imageStore.GetUrl(rightKey), category.CoverImageUrl);
    }
}

using CraftStore.Web.Data;
using CraftStore.Web.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;

namespace CraftStore.Tests;

/// <summary>
/// The standard 100-Product, 10-Category test catalog is checked in as JSON and loaded by
/// <see cref="ProductCatalogSeeder"/>, which this exercises directly (not through HTTP) since the ticket requires
/// it be "callable by tests" the same way <c>DevStaffSeeder</c> is.
/// </summary>
public class ProductCatalogSeederTests
{
    private static CraftStoreDbContext CreateContext(string dbName) =>
        new(new DbContextOptionsBuilder<CraftStoreDbContext>().UseInMemoryDatabase(dbName).Options);

    [Fact]
    public async Task EnsureSeeded_CreatesAllHundredProductsWithIdsOneToOneHundred()
    {
        await using var db = CreateContext(nameof(EnsureSeeded_CreatesAllHundredProductsWithIdsOneToOneHundred));

        await ProductCatalogSeeder.EnsureSeededAsync(db, NullLogger.Instance);

        var ids = await db.Products.Select(p => p.Id).OrderBy(id => id).ToListAsync();
        Assert.Equal(Enumerable.Range(1, 100), ids);
    }

    [Fact]
    public async Task EnsureSeeded_AlsoSeedsAllTenCategoriesWithFixedIds()
    {
        await using var db = CreateContext(nameof(EnsureSeeded_AlsoSeedsAllTenCategoriesWithFixedIds));

        await ProductCatalogSeeder.EnsureSeededAsync(db, NullLogger.Instance);

        var categoryIds = await db.Categories.Select(c => c.Id).OrderBy(id => id).ToListAsync();
        Assert.Equal(Enumerable.Range(1, 10), categoryIds);
    }

    [Fact]
    public async Task EnsureSeeded_RunTwice_CreatesNoDuplicates()
    {
        await using var db = CreateContext(nameof(EnsureSeeded_RunTwice_CreatesNoDuplicates));

        await ProductCatalogSeeder.EnsureSeededAsync(db, NullLogger.Instance);
        await ProductCatalogSeeder.EnsureSeededAsync(db, NullLogger.Instance);

        Assert.Equal(100, await db.Products.CountAsync());
    }

    [Fact]
    public async Task EnsureSeeded_PreservesAnExistingRowRatherThanDuplicatingOrOverwritingIt()
    {
        await using var db = CreateContext(nameof(EnsureSeeded_PreservesAnExistingRowRatherThanDuplicatingOrOverwritingIt));
        await db.Database.EnsureCreatedAsync();
        db.Products.Add(new Product
        {
            Id = 1,
            Name = "Hand-Edited Product",
            Brand = "Edited Brand",
            Description = "Edited by a developer after the first seed run.",
            Price = 1.23m,
            CategoryId = 1,
            Aisle = "Aisle 1",
            StockQuantity = 1
        });
        await db.SaveChangesAsync();

        await ProductCatalogSeeder.EnsureSeededAsync(db, NullLogger.Instance);

        Assert.Equal(100, await db.Products.CountAsync());
        var product = await db.Products.SingleAsync(p => p.Id == 1);
        Assert.Equal("Hand-Edited Product", product.Name);
    }

    [Fact]
    public async Task EnsureSeeded_SpreadsProductsAcrossAllTenCategoriesWithFiveToSixteenEach()
    {
        await using var db = CreateContext(nameof(EnsureSeeded_SpreadsProductsAcrossAllTenCategoriesWithFiveToSixteenEach));

        await ProductCatalogSeeder.EnsureSeededAsync(db, NullLogger.Instance);

        var countsByCategory = await db.Products
            .GroupBy(p => p.CategoryId)
            .Select(g => new { CategoryId = g.Key, Count = g.Count() })
            .ToListAsync();

        Assert.Equal(10, countsByCategory.Count);
        Assert.All(countsByCategory, c => Assert.InRange(c.Count, 5, 16));
        Assert.Equal(100, countsByCategory.Sum(c => c.Count));
    }

    [Fact]
    public async Task EnsureSeeded_IncludesOutOfStockFeaturedAndARangeOfPricesAndAisles()
    {
        await using var db = CreateContext(nameof(EnsureSeeded_IncludesOutOfStockFeaturedAndARangeOfPricesAndAisles));

        await ProductCatalogSeeder.EnsureSeededAsync(db, NullLogger.Instance);

        var products = await db.Products.ToListAsync();

        Assert.Contains(products, p => p.StockQuantity == 0);
        Assert.Contains(products, p => p.Featured);
        Assert.True(products.Min(p => p.Price) < 10m);
        Assert.True(products.Max(p => p.Price) <= 80m);
        Assert.True(products.Select(p => p.Aisle).Distinct().Count() >= 5);
    }
}

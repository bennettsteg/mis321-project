using CraftStore.Web.Data;
using CraftStore.Web.Models;
using CraftStore.Web.Services.Media;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;

namespace CraftStore.Tests;

/// <summary>
/// The standard 100-Product, 10-Category test catalog is checked in as JSON and loaded by
/// <see cref="ProductCatalogSeeder"/>, which this exercises directly (not through HTTP) since the ticket requires
/// it be "callable by tests" the same way <c>DevStaffSeeder</c> is. Ticket #14 extends the seeder to also generate
/// each Product's placeholder pictures through <see cref="IProductImageStore"/>, so these tests use a real
/// <see cref="FileProductImageStore"/> against a temporary folder (cleaned up in <see cref="Dispose"/>).
/// </summary>
public class ProductCatalogSeederTests : IDisposable
{
    private readonly string _imagesRoot = Path.Combine(Path.GetTempPath(), $"craftstore-seeder-tests-{Guid.NewGuid():N}");
    private readonly IProductImageStore _imageStore;

    public ProductCatalogSeederTests() => _imageStore = new FileProductImageStore(_imagesRoot);

    public void Dispose()
    {
        if (Directory.Exists(_imagesRoot))
            Directory.Delete(_imagesRoot, recursive: true);
    }

    private static CraftStoreDbContext CreateContext(string dbName) =>
        new(new DbContextOptionsBuilder<CraftStoreDbContext>().UseInMemoryDatabase(dbName).Options);

    [Fact]
    public async Task EnsureSeeded_CreatesAllHundredProductsWithIdsOneToOneHundred()
    {
        await using var db = CreateContext(nameof(EnsureSeeded_CreatesAllHundredProductsWithIdsOneToOneHundred));

        await ProductCatalogSeeder.EnsureSeededAsync(db, _imageStore, NullLogger.Instance);

        var ids = await db.Products.Select(p => p.Id).OrderBy(id => id).ToListAsync();
        Assert.Equal(Enumerable.Range(1, 100), ids);
    }

    [Fact]
    public async Task EnsureSeeded_AlsoSeedsAllTenCategoriesWithFixedIds()
    {
        await using var db = CreateContext(nameof(EnsureSeeded_AlsoSeedsAllTenCategoriesWithFixedIds));

        await ProductCatalogSeeder.EnsureSeededAsync(db, _imageStore, NullLogger.Instance);

        var categoryIds = await db.Categories.Select(c => c.Id).OrderBy(id => id).ToListAsync();
        Assert.Equal(Enumerable.Range(1, 10), categoryIds);
    }

    [Fact]
    public async Task EnsureSeeded_RunTwice_CreatesNoDuplicates()
    {
        await using var db = CreateContext(nameof(EnsureSeeded_RunTwice_CreatesNoDuplicates));

        await ProductCatalogSeeder.EnsureSeededAsync(db, _imageStore, NullLogger.Instance);
        await ProductCatalogSeeder.EnsureSeededAsync(db, _imageStore, NullLogger.Instance);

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

        await ProductCatalogSeeder.EnsureSeededAsync(db, _imageStore, NullLogger.Instance);

        Assert.Equal(100, await db.Products.CountAsync());
        var product = await db.Products.SingleAsync(p => p.Id == 1);
        Assert.Equal("Hand-Edited Product", product.Name);
    }

    [Fact]
    public async Task EnsureSeeded_SpreadsProductsAcrossAllTenCategoriesWithFiveToSixteenEach()
    {
        await using var db = CreateContext(nameof(EnsureSeeded_SpreadsProductsAcrossAllTenCategoriesWithFiveToSixteenEach));

        await ProductCatalogSeeder.EnsureSeededAsync(db, _imageStore, NullLogger.Instance);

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

        await ProductCatalogSeeder.EnsureSeededAsync(db, _imageStore, NullLogger.Instance);

        var products = await db.Products.ToListAsync();

        Assert.Contains(products, p => p.StockQuantity == 0);
        Assert.Contains(products, p => p.Featured);
        Assert.True(products.Min(p => p.Price) < 10m);
        Assert.True(products.Max(p => p.Price) <= 80m);
        Assert.True(products.Select(p => p.Aisle).Distinct().Count() >= 5);
    }

    [Fact]
    public async Task EnsureSeeded_GivesEveryProductOneToFourImages()
    {
        await using var db = CreateContext(nameof(EnsureSeeded_GivesEveryProductOneToFourImages));

        await ProductCatalogSeeder.EnsureSeededAsync(db, _imageStore, NullLogger.Instance);

        var countsByProduct = await db.ProductImages
            .GroupBy(i => i.ProductId)
            .Select(g => new { ProductId = g.Key, Count = g.Count() })
            .ToListAsync();

        Assert.Equal(100, countsByProduct.Count);
        Assert.All(countsByProduct, c => Assert.InRange(c.Count, 1, 4));
    }

    [Fact]
    public async Task EnsureSeeded_GivesEveryProductExactlyOnePrimaryImage()
    {
        await using var db = CreateContext(nameof(EnsureSeeded_GivesEveryProductExactlyOnePrimaryImage));

        await ProductCatalogSeeder.EnsureSeededAsync(db, _imageStore, NullLogger.Instance);

        var primaryCountsByProduct = await db.ProductImages
            .Where(i => i.IsPrimary)
            .GroupBy(i => i.ProductId)
            .Select(g => new { ProductId = g.Key, Count = g.Count() })
            .ToListAsync();

        Assert.Equal(100, primaryCountsByProduct.Count);
        Assert.All(primaryCountsByProduct, c => Assert.Equal(1, c.Count));
    }

    [Fact]
    public async Task EnsureSeeded_ImagesHaveAltTextAndPositiveDimensions()
    {
        await using var db = CreateContext(nameof(EnsureSeeded_ImagesHaveAltTextAndPositiveDimensions));

        await ProductCatalogSeeder.EnsureSeededAsync(db, _imageStore, NullLogger.Instance);

        var images = await db.ProductImages.ToListAsync();

        Assert.All(images, i => Assert.False(string.IsNullOrWhiteSpace(i.AltText)));
        Assert.All(images, i => Assert.True(i.Width > 0 && i.Height > 0));
    }

    [Fact]
    public async Task EnsureSeeded_RunTwice_DoesNotDuplicateImages()
    {
        await using var db = CreateContext(nameof(EnsureSeeded_RunTwice_DoesNotDuplicateImages));

        await ProductCatalogSeeder.EnsureSeededAsync(db, _imageStore, NullLogger.Instance);
        var countAfterFirstRun = await db.ProductImages.CountAsync();

        await ProductCatalogSeeder.EnsureSeededAsync(db, _imageStore, NullLogger.Instance);
        var countAfterSecondRun = await db.ProductImages.CountAsync();

        Assert.Equal(countAfterFirstRun, countAfterSecondRun);
    }

    [Fact]
    public async Task EnsureSeeded_DoesNotGenerateImagesForAProductThatAlreadyHasSome()
    {
        await using var db = CreateContext(nameof(EnsureSeeded_DoesNotGenerateImagesForAProductThatAlreadyHasSome));
        await db.Database.EnsureCreatedAsync();
        db.Products.Add(new Product
        {
            Id = 1,
            Name = "Hand-Edited Product",
            Brand = "Edited Brand",
            Description = "Already has a hand-curated picture before the seeder runs.",
            Price = 1.23m,
            CategoryId = 1,
            Aisle = "Aisle 1",
            StockQuantity = 1
        });
        db.ProductImages.Add(new ProductImage
        {
            ProductId = 1,
            StorageKey = "hand-curated.svg",
            IsPrimary = true,
            SortOrder = 0,
            AltText = "Hand-curated picture",
            Width = 10,
            Height = 10
        });
        await db.SaveChangesAsync();

        await ProductCatalogSeeder.EnsureSeededAsync(db, _imageStore, NullLogger.Instance);

        var imagesForProductOne = await db.ProductImages.Where(i => i.ProductId == 1).ToListAsync();
        Assert.Single(imagesForProductOne);
        Assert.Equal("hand-curated.svg", imagesForProductOne[0].StorageKey);
    }
}

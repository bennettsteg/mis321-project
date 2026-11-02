using CraftStore.Web.Contracts;
using CraftStore.Web.Data;
using CraftStore.Web.Models;
using CraftStore.Web.Services;
using Microsoft.EntityFrameworkCore;

namespace CraftStore.Tests;

public class ProductCatalogServiceTests
{
    // Fixture notes for the search-text tests below: each Product's Name, Brand, and Description are deliberately
    // distinct strings so a search term can be chosen that hits exactly one field. The "Fiber Arts" Category name
    // contains "arts", a substring that appears in no Product's Name/Brand/Description, so a search for "arts" can
    // only match via the Category-name join.
    private static CraftStoreDbContext CreateContext(string dbName)
    {
        var options = new DbContextOptionsBuilder<CraftStoreDbContext>()
            .UseInMemoryDatabase(dbName)
            .Options;
        var context = new CraftStoreDbContext(options);

        var paint = new Category { Id = 1, Name = "Paint" };
        var fiberArts = new Category { Id = 2, Name = "Fiber Arts" };
        context.Categories.AddRange(paint, fiberArts);

        context.Products.AddRange(
            new Product { Id = 1, Name = "Acrylic Paint Set", Price = 12.99m, CategoryId = 1, Category = paint, Aisle = "Aisle 5", StockQuantity = 10, Description = "Nine vivid tones for canvas work.", Brand = "Prismatic" },
            new Product { Id = 2, Name = "Watercolor Tubes", Price = 24.50m, CategoryId = 1, Category = paint, Aisle = "Aisle 5", StockQuantity = 0, Description = "Smooth pigment in collapsible tubes.", Brand = "AquaHue" },
            new Product { Id = 3, Name = "Wool Skein", Price = 6.00m, CategoryId = 2, Category = fiberArts, Aisle = "Aisle 2", StockQuantity = 40, Description = "Chunky skeins for cold-weather knits.", Brand = "CozyCraft" },
            new Product { Id = 4, Name = "Cotton Skein", Price = 8.25m, CategoryId = 2, Category = fiberArts, Aisle = "Aisle 2", StockQuantity = 15, Description = "Lightweight skeins for summer crochet.", Brand = "ThreadWorks" }
        );
        context.SaveChanges();
        return context;
    }

    [Fact]
    public async Task GetProducts_WithNoFilters_ReturnsAllProductsAndTotalCount()
    {
        await using var context = CreateContext(nameof(GetProducts_WithNoFilters_ReturnsAllProductsAndTotalCount));
        var service = new ProductCatalogService(context, new FakeProductImageStore());

        var result = await service.GetProductsAsync(new ProductFilter());

        Assert.Equal(4, result.Items.Count);
        Assert.Equal(4, result.TotalCount);
    }

    [Fact]
    public async Task GetProducts_FilteredByCategory_ReturnsOnlyThatCategory()
    {
        await using var context = CreateContext(nameof(GetProducts_FilteredByCategory_ReturnsOnlyThatCategory));
        var service = new ProductCatalogService(context, new FakeProductImageStore());

        var result = await service.GetProductsAsync(new ProductFilter { CategoryId = 2 });

        Assert.Equal(2, result.Items.Count);
        Assert.All(result.Items, p => Assert.Equal("Fiber Arts", p.CategoryName));
    }

    [Fact]
    public async Task GetProducts_FilteredByPriceRange_ReturnsProductsWithinRange()
    {
        await using var context = CreateContext(nameof(GetProducts_FilteredByPriceRange_ReturnsProductsWithinRange));
        var service = new ProductCatalogService(context, new FakeProductImageStore());

        var result = await service.GetProductsAsync(new ProductFilter { MinPrice = 7m, MaxPrice = 20m });

        Assert.Equal(new[] { "Acrylic Paint Set", "Cotton Skein" }, result.Items.Select(p => p.Name).OrderBy(n => n));
    }

    [Fact]
    public async Task GetProducts_InStockOnly_ExcludesZeroStockProducts()
    {
        await using var context = CreateContext(nameof(GetProducts_InStockOnly_ExcludesZeroStockProducts));
        var service = new ProductCatalogService(context, new FakeProductImageStore());

        var result = await service.GetProductsAsync(new ProductFilter { InStockOnly = true });

        Assert.Equal(3, result.Items.Count);
        Assert.DoesNotContain(result.Items, p => p.Name == "Watercolor Tubes");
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

        var product = Assert.Single(result.Items);
        Assert.Equal("Acrylic Paint Set", product.Name);
    }

    [Fact]
    public async Task GetProducts_IncludesAisleForLocationLookup()
    {
        await using var context = CreateContext(nameof(GetProducts_IncludesAisleForLocationLookup));
        var service = new ProductCatalogService(context, new FakeProductImageStore());

        var result = await service.GetProductsAsync(new ProductFilter());

        Assert.All(result.Items, p => Assert.False(string.IsNullOrWhiteSpace(p.Aisle)));
    }

    [Fact]
    public async Task GetProducts_SearchText_MatchesNameCaseInsensitively()
    {
        await using var context = CreateContext(nameof(GetProducts_SearchText_MatchesNameCaseInsensitively));
        var service = new ProductCatalogService(context, new FakeProductImageStore());

        var result = await service.GetProductsAsync(new ProductFilter { SearchText = "aCrYlIc" });

        var product = Assert.Single(result.Items);
        Assert.Equal("Acrylic Paint Set", product.Name);
        Assert.Equal(1, result.TotalCount);
    }

    [Fact]
    public async Task GetProducts_SearchText_MatchesBrandCaseInsensitively()
    {
        await using var context = CreateContext(nameof(GetProducts_SearchText_MatchesBrandCaseInsensitively));
        var service = new ProductCatalogService(context, new FakeProductImageStore());

        var result = await service.GetProductsAsync(new ProductFilter { SearchText = "AQUAHUE" });

        var product = Assert.Single(result.Items);
        Assert.Equal("Watercolor Tubes", product.Name);
    }

    [Fact]
    public async Task GetProducts_SearchText_MatchesDescriptionCaseInsensitively()
    {
        await using var context = CreateContext(nameof(GetProducts_SearchText_MatchesDescriptionCaseInsensitively));
        var service = new ProductCatalogService(context, new FakeProductImageStore());

        var result = await service.GetProductsAsync(new ProductFilter { SearchText = "crochet" });

        var product = Assert.Single(result.Items);
        Assert.Equal("Cotton Skein", product.Name);
    }

    [Fact]
    public async Task GetProducts_SearchText_MatchesCategoryNameCaseInsensitively()
    {
        await using var context = CreateContext(nameof(GetProducts_SearchText_MatchesCategoryNameCaseInsensitively));
        var service = new ProductCatalogService(context, new FakeProductImageStore());

        var result = await service.GetProductsAsync(new ProductFilter { SearchText = "ARTS" });

        Assert.Equal(2, result.Items.Count);
        Assert.All(result.Items, p => Assert.Equal("Fiber Arts", p.CategoryName));
    }

    [Fact]
    public async Task GetProducts_SearchText_CombinedWithCategoryFilter_AppliesBoth()
    {
        await using var context = CreateContext(nameof(GetProducts_SearchText_CombinedWithCategoryFilter_AppliesBoth));
        var service = new ProductCatalogService(context, new FakeProductImageStore());

        // "skein" matches both Fiber Arts products by name, but CategoryId narrows it to one Category
        // (a no-op here since both already share that Category) while proving search and filter compose.
        var result = await service.GetProductsAsync(new ProductFilter { SearchText = "skein", CategoryId = 2 });

        Assert.Equal(2, result.Items.Count);

        var excluded = await service.GetProductsAsync(new ProductFilter { SearchText = "skein", CategoryId = 1 });
        Assert.Empty(excluded.Items);
    }

    [Fact]
    public async Task GetProducts_SearchText_CombinedWithPriceAndStockFilters_AppliesAll()
    {
        await using var context = CreateContext(nameof(GetProducts_SearchText_CombinedWithPriceAndStockFilters_AppliesAll));
        var service = new ProductCatalogService(context, new FakeProductImageStore());

        // Both paint Products' descriptions share "tones"/"pigment"? No - search on "Paint" (category name,
        // also present in Product 1's name) combined with price/stock narrows to the single in-stock match.
        var result = await service.GetProductsAsync(new ProductFilter
        {
            SearchText = "paint",
            InStockOnly = true,
            MaxPrice = 20m
        });

        var product = Assert.Single(result.Items);
        Assert.Equal("Acrylic Paint Set", product.Name);
    }

    [Fact]
    public async Task GetProducts_SearchText_WhenNothingMatches_ReturnsEmptyResultWithZeroTotalCount()
    {
        await using var context = CreateContext(nameof(GetProducts_SearchText_WhenNothingMatches_ReturnsEmptyResultWithZeroTotalCount));
        var service = new ProductCatalogService(context, new FakeProductImageStore());

        var result = await service.GetProductsAsync(new ProductFilter { SearchText = "no-such-product-exists" });

        Assert.Empty(result.Items);
        Assert.Equal(0, result.TotalCount);
    }

    [Fact]
    public async Task GetProducts_SearchText_BlankOrWhitespace_ReturnsTheWholeCatalog()
    {
        await using var context = CreateContext(nameof(GetProducts_SearchText_BlankOrWhitespace_ReturnsTheWholeCatalog));
        var service = new ProductCatalogService(context, new FakeProductImageStore());

        var result = await service.GetProductsAsync(new ProductFilter { SearchText = "   " });

        Assert.Equal(4, result.TotalCount);
    }

    // Fixture for sort tests (ticket #17): Id10 and Id11 deliberately share a Price (10.00) so the price-sort
    // assertions also prove the stable tiebreak (ascending Id) runs when the primary key ties.
    private static CraftStoreDbContext CreateSortContext(string dbName)
    {
        var options = new DbContextOptionsBuilder<CraftStoreDbContext>()
            .UseInMemoryDatabase(dbName)
            .Options;
        var context = new CraftStoreDbContext(options);

        var category = new Category { Id = 1, Name = "Craft" };
        context.Categories.Add(category);

        context.Products.AddRange(
            new Product { Id = 5, Name = "Banana Yarn", Price = 20.00m, CategoryId = 1, Category = category, Aisle = "Aisle 1", StockQuantity = 5, Description = "d", Brand = "b", Featured = false },
            new Product { Id = 3, Name = "Apple Thread", Price = 20.00m, CategoryId = 1, Category = category, Aisle = "Aisle 1", StockQuantity = 5, Description = "d", Brand = "b", Featured = false },
            new Product { Id = 8, Name = "Cedar Beads", Price = 5.00m, CategoryId = 1, Category = category, Aisle = "Aisle 1", StockQuantity = 5, Description = "d", Brand = "b", Featured = true },
            new Product { Id = 1, Name = "Delta Felt", Price = 35.00m, CategoryId = 1, Category = category, Aisle = "Aisle 1", StockQuantity = 5, Description = "d", Brand = "b", Featured = false }
        );
        context.SaveChanges();
        return context;
    }

    [Fact]
    public async Task GetProducts_SortedByPriceLowToHigh_OrdersByPriceThenBreaksTiesById()
    {
        await using var context = CreateSortContext(nameof(GetProducts_SortedByPriceLowToHigh_OrdersByPriceThenBreaksTiesById));
        var service = new ProductCatalogService(context, new FakeProductImageStore());

        var result = await service.GetProductsAsync(new ProductFilter { Sort = ProductSortOption.PriceLowToHigh });

        // Id8 (5.00), then the 20.00 tie broken by ascending Id (Id3 before Id5), then Id1 (35.00).
        Assert.Equal(new[] { 8, 3, 5, 1 }, result.Items.Select(p => p.Id));
    }

    [Fact]
    public async Task GetProducts_SortedByPriceHighToLow_OrdersByPriceDescendingThenBreaksTiesById()
    {
        await using var context = CreateSortContext(nameof(GetProducts_SortedByPriceHighToLow_OrdersByPriceDescendingThenBreaksTiesById));
        var service = new ProductCatalogService(context, new FakeProductImageStore());

        var result = await service.GetProductsAsync(new ProductFilter { Sort = ProductSortOption.PriceHighToLow });

        // Id1 (35.00), then the 20.00 tie still broken by ascending Id (Id3 before Id5), then Id8 (5.00).
        Assert.Equal(new[] { 1, 3, 5, 8 }, result.Items.Select(p => p.Id));
    }

    [Fact]
    public async Task GetProducts_SortedByNameAToZ_OrdersAlphabetically()
    {
        await using var context = CreateSortContext(nameof(GetProducts_SortedByNameAToZ_OrdersAlphabetically));
        var service = new ProductCatalogService(context, new FakeProductImageStore());

        var result = await service.GetProductsAsync(new ProductFilter { Sort = ProductSortOption.NameAToZ });

        Assert.Equal(new[] { "Apple Thread", "Banana Yarn", "Cedar Beads", "Delta Felt" }, result.Items.Select(p => p.Name));
    }

    [Fact]
    public async Task GetProducts_SortedByFeatured_PutsFeaturedFirstThenBreaksTiesById()
    {
        await using var context = CreateSortContext(nameof(GetProducts_SortedByFeatured_PutsFeaturedFirstThenBreaksTiesById));
        var service = new ProductCatalogService(context, new FakeProductImageStore());

        var result = await service.GetProductsAsync(new ProductFilter { Sort = ProductSortOption.Featured });

        // Id8 is the only Featured Product; the rest are ordered by ascending Id as the tiebreak.
        Assert.Equal(new[] { 8, 1, 3, 5 }, result.Items.Select(p => p.Id));
    }

    [Fact]
    public async Task GetProducts_DefaultSort_IsFeatured()
    {
        await using var context = CreateSortContext(nameof(GetProducts_DefaultSort_IsFeatured));
        var service = new ProductCatalogService(context, new FakeProductImageStore());

        var result = await service.GetProductsAsync(new ProductFilter());

        Assert.Equal(new[] { 8, 1, 3, 5 }, result.Items.Select(p => p.Id));
    }

    // Fixture for pagination tests (ticket #17): generates `count` Products with sequential Ids 1..count, so the
    // default (Featured) sort - none of these are Featured - falls back entirely to the ascending-Id tiebreak,
    // making page contents predictable (page N holds Ids ((N-1)*24+1) through min(N*24, count)).
    private static CraftStoreDbContext CreateManyProductsContext(string dbName, int count)
    {
        var options = new DbContextOptionsBuilder<CraftStoreDbContext>()
            .UseInMemoryDatabase(dbName)
            .Options;
        var context = new CraftStoreDbContext(options);

        var category = new Category { Id = 1, Name = "Craft" };
        context.Categories.Add(category);

        for (var id = 1; id <= count; id++)
        {
            context.Products.Add(new Product
            {
                Id = id,
                Name = $"Product {id:D3}",
                Price = 10.00m,
                CategoryId = 1,
                Category = category,
                Aisle = "Aisle 1",
                StockQuantity = 5,
                Description = "d",
                Brand = "b"
            });
        }

        context.SaveChanges();
        return context;
    }

    [Fact]
    public async Task GetProducts_ExactlyOnePageOfResults_ReturnsAllOfThemOnPageOne()
    {
        await using var context = CreateManyProductsContext(nameof(GetProducts_ExactlyOnePageOfResults_ReturnsAllOfThemOnPageOne), 24);
        var service = new ProductCatalogService(context, new FakeProductImageStore());

        var result = await service.GetProductsAsync(new ProductFilter { Page = 1 });

        Assert.Equal(24, result.Items.Count);
        Assert.Equal(24, result.TotalCount);
        Assert.Equal(Enumerable.Range(1, 24), result.Items.Select(p => p.Id));
    }

    [Fact]
    public async Task GetProducts_OneOverAPage_FirstPageHasAFullPageAndSecondPageHasTheRemainder()
    {
        await using var context = CreateManyProductsContext(nameof(GetProducts_OneOverAPage_FirstPageHasAFullPageAndSecondPageHasTheRemainder), 25);
        var service = new ProductCatalogService(context, new FakeProductImageStore());

        var firstPage = await service.GetProductsAsync(new ProductFilter { Page = 1 });
        var secondPage = await service.GetProductsAsync(new ProductFilter { Page = 2 });

        Assert.Equal(Enumerable.Range(1, 24), firstPage.Items.Select(p => p.Id));
        Assert.Equal(25, firstPage.TotalCount);
        Assert.Equal(new[] { 25 }, secondPage.Items.Select(p => p.Id));
        Assert.Equal(25, secondPage.TotalCount);
    }

    [Fact]
    public async Task GetProducts_LastPageIsPartial_ReturnsOnlyTheRemainingItems()
    {
        await using var context = CreateManyProductsContext(nameof(GetProducts_LastPageIsPartial_ReturnsOnlyTheRemainingItems), 100);
        var service = new ProductCatalogService(context, new FakeProductImageStore());

        var lastPage = await service.GetProductsAsync(new ProductFilter { Page = 5 });

        Assert.Equal(new[] { 97, 98, 99, 100 }, lastPage.Items.Select(p => p.Id));
        Assert.Equal(100, lastPage.TotalCount);
    }

    [Fact]
    public async Task GetProducts_PageNumberPastTheEnd_ClampsToTheLastPageInsteadOfErroring()
    {
        await using var context = CreateManyProductsContext(nameof(GetProducts_PageNumberPastTheEnd_ClampsToTheLastPageInsteadOfErroring), 25);
        var service = new ProductCatalogService(context, new FakeProductImageStore());

        var result = await service.GetProductsAsync(new ProductFilter { Page = 999 });

        Assert.Equal(new[] { 25 }, result.Items.Select(p => p.Id)); // page 2, the actual last page
        Assert.Equal(25, result.TotalCount);
    }

    [Fact]
    public async Task GetProducts_NonPositivePage_ClampsToPageOneInsteadOfErroring()
    {
        await using var context = CreateManyProductsContext(nameof(GetProducts_NonPositivePage_ClampsToPageOneInsteadOfErroring), 25);
        var service = new ProductCatalogService(context, new FakeProductImageStore());

        var result = await service.GetProductsAsync(new ProductFilter { Page = 0 });

        Assert.Equal(Enumerable.Range(1, 24), result.Items.Select(p => p.Id));
    }

    [Fact]
    public async Task GetProducts_ProductWithNoImages_HasANullPrimaryImageUrl()
    {
        await using var context = CreateContext(nameof(GetProducts_ProductWithNoImages_HasANullPrimaryImageUrl));
        var service = new ProductCatalogService(context, new FakeProductImageStore());

        var result = await service.GetProductsAsync(new ProductFilter { CategoryId = 1 });

        Assert.All(result.Items, p => Assert.Null(p.PrimaryImageUrl));
    }

    [Fact]
    public async Task GetProductById_UnknownId_ReturnsNull()
    {
        await using var context = CreateContext(nameof(GetProductById_UnknownId_ReturnsNull));
        var service = new ProductCatalogService(context, new FakeProductImageStore());

        var result = await service.GetProductByIdAsync(999999);

        Assert.Null(result);
    }

    [Fact]
    public async Task GetProductById_KnownId_ReturnsDetailWithImagesInGalleryOrder()
    {
        await using var context = CreateContext(nameof(GetProductById_KnownId_ReturnsDetailWithImagesInGalleryOrder));
        var imageStore = new FakeProductImageStore();
        var primaryKey = await imageStore.SaveAsync(new MemoryStream([1]), ".svg");
        var secondKey = await imageStore.SaveAsync(new MemoryStream([2]), ".svg");
        context.ProductImages.Add(new ProductImage
        {
            ProductId = 1, StorageKey = secondKey, IsPrimary = false, SortOrder = 0,
            AltText = "Acrylic Paint Set (view 2)", Width = 600, Height = 600
        });
        context.ProductImages.Add(new ProductImage
        {
            ProductId = 1, StorageKey = primaryKey, IsPrimary = true, SortOrder = 1,
            AltText = "Acrylic Paint Set", Width = 600, Height = 600
        });
        await context.SaveChangesAsync();
        var service = new ProductCatalogService(context, imageStore);

        var result = await service.GetProductByIdAsync(1);

        Assert.NotNull(result);
        Assert.Equal("Acrylic Paint Set", result.Name);
        Assert.Equal("Prismatic", result.Brand);
        Assert.Equal(12.99m, result.Price);
        Assert.Equal("Nine vivid tones for canvas work.", result.Description);
        Assert.Equal(1, result.CategoryId);
        Assert.Equal("Paint", result.CategoryName);
        Assert.Equal("Aisle 5", result.Aisle);
        Assert.True(result.InStock);
        Assert.Equal(10, result.StockQuantity);

        // Primary Image first regardless of SortOrder - see ADR 0006 / ProductImageGalleryTests.
        Assert.Equal(2, result.Images.Count);
        Assert.Equal(imageStore.GetUrl(primaryKey), result.Images[0].Url);
        Assert.Equal("Acrylic Paint Set", result.Images[0].AltText);
        Assert.Equal(imageStore.GetUrl(secondKey), result.Images[1].Url);
        Assert.Equal("Acrylic Paint Set (view 2)", result.Images[1].AltText);
    }

    [Fact]
    public async Task GetProductById_ProductWithNoImages_HasAnEmptyNotNullImagesList()
    {
        await using var context = CreateContext(nameof(GetProductById_ProductWithNoImages_HasAnEmptyNotNullImagesList));
        var service = new ProductCatalogService(context, new FakeProductImageStore());

        var result = await service.GetProductByIdAsync(1);

        Assert.NotNull(result);
        Assert.Empty(result.Images);
    }

    [Fact]
    public async Task GetFeaturedProducts_ReturnsOnlyFeaturedProductsOrderedById()
    {
        await using var context = CreateSortContext(nameof(GetFeaturedProducts_ReturnsOnlyFeaturedProductsOrderedById));
        var service = new ProductCatalogService(context, new FakeProductImageStore());

        var result = await service.GetFeaturedProductsAsync();

        // Only Id8 ("Cedar Beads") is Featured in CreateSortContext's fixture.
        var product = Assert.Single(result);
        Assert.Equal(8, product.Id);
        Assert.Equal("Cedar Beads", product.Name);
        Assert.Equal(5.00m, product.Price);
    }

    [Fact]
    public async Task GetFeaturedProducts_WhenNoneAreFeatured_ReturnsAnEmptyList()
    {
        await using var context = CreateContext(nameof(GetFeaturedProducts_WhenNoneAreFeatured_ReturnsAnEmptyList));
        var service = new ProductCatalogService(context, new FakeProductImageStore());

        var result = await service.GetFeaturedProductsAsync();

        Assert.Empty(result);
    }

    [Fact]
    public async Task GetFeaturedProducts_ExposesThePrimaryImageUrlWhenOnePresent()
    {
        await using var context = CreateSortContext(nameof(GetFeaturedProducts_ExposesThePrimaryImageUrlWhenOnePresent));
        var imageStore = new FakeProductImageStore();
        var key = await imageStore.SaveAsync(new MemoryStream([4, 2]), ".svg");
        context.ProductImages.Add(new ProductImage
        {
            ProductId = 8, StorageKey = key, IsPrimary = true, SortOrder = 0, AltText = "Cedar Beads", Width = 600, Height = 600
        });
        await context.SaveChangesAsync();
        var service = new ProductCatalogService(context, imageStore);

        var result = await service.GetFeaturedProductsAsync();

        var product = Assert.Single(result);
        Assert.Equal(imageStore.GetUrl(key), product.PrimaryImageUrl);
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

        var product = result.Items.Single(p => p.Id == 1);
        Assert.Equal(imageStore.GetUrl(key), product.PrimaryImageUrl);
    }
}

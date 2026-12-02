using CraftStore.Web.Data;
using CraftStore.Web.Models;
using Microsoft.EntityFrameworkCore;
using Xunit.Abstractions;

namespace CraftStore.Tests;

/// <summary>
/// Verifies on real MySQL (Pomelo) what InMemory can't: at most one Primary Image per Product, via the generated
/// <c>PrimaryOwner</c> column's unique index (ADR 0006, ticket #14; see <see cref="CraftStoreDbContext"/>'s
/// <see cref="ProductImage"/> configuration).
/// Tests skip (a runtime check via <see cref="SkipUnlessMySqlConfiguredAsync"/>, since xUnit 2.9.3 has no
/// conditional skip) unless <c>CRAFTSTORE_MYSQL_TEST_CONNECTION</c> is set; see README.md "Verifying the
/// one-Primary-Image rule on real MySQL".
/// The original STORED column failed on real MySQL with errno 1215 "Cannot add foreign key constraint" (InnoDB
/// rejects STORED columns reading a cascade-deleted FK). PrimaryOwner is now VIRTUAL, which still supports the
/// unique index; these tests prove it live.
/// </summary>
public class MySqlProductImagePrimaryConstraintTests
{
    private const string ConnectionStringEnvVar = "CRAFTSTORE_MYSQL_TEST_CONNECTION";

    private readonly ITestOutputHelper _output;

    public MySqlProductImagePrimaryConstraintTests(ITestOutputHelper output) => _output = output;

    /// <summary>
    /// The connection string, or null to skip. Read only from the environment, so no credential is checked in.
    /// </summary>
    private static string? GetConfiguredConnectionString() =>
        Environment.GetEnvironmentVariable(ConnectionStringEnvVar);

    /// <summary>
    /// Skip gate: returns null (after logging why) if unconfigured, else a context with migrations applied.
    /// </summary>
    private async Task<CraftStoreDbContext?> SkipUnlessMySqlConfiguredAsync()
    {
        var connectionString = GetConfiguredConnectionString();
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            _output.WriteLine(
                $"Skipped: {ConnectionStringEnvVar} is not set. See README.md for how to run this test against " +
                "a real MySQL instance.");
            return null;
        }

        var context = CreateContext(connectionString);
        await context.Database.MigrateAsync();
        return context;
    }

    private static CraftStoreDbContext CreateContext(string connectionString)
    {
        var options = new DbContextOptionsBuilder<CraftStoreDbContext>()
            .UseMySql(connectionString, ServerVersion.AutoDetect(connectionString))
            .Options;
        return new CraftStoreDbContext(options);
    }

    /// <summary>Category Id 1 ("Paint") is always present - seeded by HasData in InitialCreate, never removed.</summary>
    private static async Task<Product> CreateTestProductAsync(CraftStoreDbContext context, string name)
    {
        var product = new Product
        {
            Name = name,
            Price = 1.00m,
            CategoryId = 1,
            Aisle = "Test Aisle",
            StockQuantity = 1,
            Brand = "Test Brand",
            Description = "Created by MySqlProductImagePrimaryConstraintTests; safe to delete.",
        };
        context.Products.Add(product);
        await context.SaveChangesAsync();
        return product;
    }

    private static ProductImage NewImage(int productId, bool isPrimary, string storageKey) => new()
    {
        ProductId = productId,
        IsPrimary = isPrimary,
        StorageKey = storageKey,
        AltText = storageKey,
        SortOrder = 0,
        Width = 1,
        Height = 1,
    };

    /// <summary>Deletes the test Product; cascade delete is expected to remove any ProductImage rows with it.</summary>
    private static async Task DeleteTestProductAsync(CraftStoreDbContext context, int productId)
    {
        var product = await context.Products.FindAsync(productId);
        if (product is not null)
        {
            context.Products.Remove(product);
            await context.SaveChangesAsync();
        }
    }

    [Fact]
    public async Task Migration_AppliesCleanlyAndLeavesNoPendingMigrations()
    {
        using var context = await SkipUnlessMySqlConfiguredAsync();
        if (context is null) return;

        var pending = await context.Database.GetPendingMigrationsAsync();

        Assert.Empty(pending);
    }

    [Fact]
    public async Task SecondPrimaryImage_ForSameProduct_IsRejectedByDatabase()
    {
        using var context = await SkipUnlessMySqlConfiguredAsync();
        if (context is null) return;

        var product = await CreateTestProductAsync(context, nameof(SecondPrimaryImage_ForSameProduct_IsRejectedByDatabase));
        try
        {
            context.ProductImages.Add(NewImage(product.Id, isPrimary: true, storageKey: "first.svg"));
            await context.SaveChangesAsync();

            context.ProductImages.Add(NewImage(product.Id, isPrimary: true, storageKey: "second.svg"));

            // EF knows nothing of PrimaryOwner or its index, so the exception comes from MySQL, proving the
            // database-level constraint.
            var ex = await Assert.ThrowsAsync<DbUpdateException>(() => context.SaveChangesAsync());
            Assert.Contains("Duplicate entry", ex.InnerException?.Message ?? ex.Message);
        }
        finally
        {
            await DeleteTestProductAsync(context, product.Id);
        }
    }

    [Fact]
    public async Task PrimaryImage_ForADifferentProduct_SucceedsIndependently()
    {
        using var context = await SkipUnlessMySqlConfiguredAsync();
        if (context is null) return;

        var productA = await CreateTestProductAsync(context, nameof(PrimaryImage_ForADifferentProduct_SucceedsIndependently) + "-A");
        var productB = await CreateTestProductAsync(context, nameof(PrimaryImage_ForADifferentProduct_SucceedsIndependently) + "-B");
        try
        {
            context.ProductImages.Add(NewImage(productA.Id, isPrimary: true, storageKey: "a-primary.svg"));
            context.ProductImages.Add(NewImage(productB.Id, isPrimary: true, storageKey: "b-primary.svg"));

            // Each Product's primary has its own PrimaryOwner value (its id), so this should succeed.
            await context.SaveChangesAsync();

            var imageCount = await context.ProductImages
                .Where(i => i.ProductId == productA.Id || i.ProductId == productB.Id)
                .CountAsync();
            Assert.Equal(2, imageCount);
        }
        finally
        {
            await DeleteTestProductAsync(context, productA.Id);
            await DeleteTestProductAsync(context, productB.Id);
        }
    }

    [Fact]
    public async Task MultipleNonPrimaryImages_ForSameProduct_AreAllAllowed()
    {
        using var context = await SkipUnlessMySqlConfiguredAsync();
        if (context is null) return;

        var product = await CreateTestProductAsync(context, nameof(MultipleNonPrimaryImages_ForSameProduct_AreAllAllowed));
        try
        {
            // PrimaryOwner is NULL for every non-primary row; MySQL's unique index permits unlimited NULLs.
            context.ProductImages.Add(NewImage(product.Id, isPrimary: false, storageKey: "gallery-1.svg"));
            context.ProductImages.Add(NewImage(product.Id, isPrimary: false, storageKey: "gallery-2.svg"));
            context.ProductImages.Add(NewImage(product.Id, isPrimary: false, storageKey: "gallery-3.svg"));

            await context.SaveChangesAsync();

            var count = await context.ProductImages.CountAsync(i => i.ProductId == product.Id);
            Assert.Equal(3, count);
        }
        finally
        {
            await DeleteTestProductAsync(context, product.Id);
        }
    }

    [Fact]
    public async Task DeletingAProduct_CascadeDeletesItsProductImages()
    {
        using var context = await SkipUnlessMySqlConfiguredAsync();
        if (context is null) return;

        var product = await CreateTestProductAsync(context, nameof(DeletingAProduct_CascadeDeletesItsProductImages));
        context.ProductImages.Add(NewImage(product.Id, isPrimary: true, storageKey: "cascade-primary.svg"));
        context.ProductImages.Add(NewImage(product.Id, isPrimary: false, storageKey: "cascade-gallery.svg"));
        await context.SaveChangesAsync();

        await DeleteTestProductAsync(context, product.Id);

        var remaining = await context.ProductImages.CountAsync(i => i.ProductId == product.Id);
        Assert.Equal(0, remaining);
    }
}

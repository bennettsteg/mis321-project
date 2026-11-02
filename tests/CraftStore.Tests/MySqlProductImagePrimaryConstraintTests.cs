using CraftStore.Web.Data;
using CraftStore.Web.Models;
using Microsoft.EntityFrameworkCore;
using Xunit.Abstractions;

namespace CraftStore.Tests;

/// <summary>
/// Verifies, against a real MySQL instance via the project's Pomelo provider, the guarantee ADR 0006 and ticket
/// #14 describe but that EF Core's InMemory provider (used everywhere else in this suite) cannot prove: at most
/// one Primary Image per Product, enforced by a generated <c>PrimaryOwner</c> column with a unique index (see
/// <see cref="CraftStoreDbContext"/>'s configuration of <see cref="ProductImage"/>).
///
/// Every test here is skipped - cleanly, via <see cref="SkipUnlessMySqlConfiguredAsync"/> - unless the
/// <c>CRAFTSTORE_MYSQL_TEST_CONNECTION</c> environment variable names a real MySQL connection string. xUnit 2.9.3
/// (this project's version) has no built-in conditional skip and no Skippable-style package is referenced, so
/// this is a plain runtime check at the top of each test that writes to test output and returns early - see
/// README.md "Verifying the one-Primary-Image rule on real MySQL" for how to set the variable and run these.
///
/// While investigating this ticket, running the (then-)migration against a clean real MySQL database failed with
/// "Cannot add foreign key constraint" (MySQL errno 1215): InnoDB rejects a STORED generated column that reads a
/// cascade-deleted foreign key's own column. <see cref="CraftStoreDbContext"/> now configures PrimaryOwner as
/// VIRTUAL instead, which has no such restriction and still supports the unique index - these tests prove that
/// fix against a live database rather than just asserting it compiles.
/// </summary>
public class MySqlProductImagePrimaryConstraintTests
{
    private const string ConnectionStringEnvVar = "CRAFTSTORE_MYSQL_TEST_CONNECTION";

    private readonly ITestOutputHelper _output;

    public MySqlProductImagePrimaryConstraintTests(ITestOutputHelper output) => _output = output;

    /// <summary>
    /// Returns the configured connection string, or null if these tests should be skipped. Reads only the
    /// environment variable - never a committed file - so no real credential can end up checked in.
    /// </summary>
    private static string? GetConfiguredConnectionString() =>
        Environment.GetEnvironmentVariable(ConnectionStringEnvVar);

    /// <summary>
    /// The skip gate every test method calls first. Returns null (meaning "skip") after writing an explanatory
    /// line to test output when no connection string is configured; otherwise returns a ready-to-use context
    /// whose schema is guaranteed up to date (migrations applied).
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

            // EF Core has no client-side knowledge of the shadow PrimaryOwner column or its unique index - it
            // sends the INSERT and the exception below comes from MySQL rejecting the duplicate key, proving the
            // database-level constraint rather than any check-before-save on the .NET side.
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

            // Each Product's own primary maps to a different PrimaryOwner value (its own id), so the shared unique
            // index never sees a duplicate - this is expected to succeed with no exception.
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

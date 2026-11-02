using System.Reflection;
using System.Text.Json;
using System.Text.Json.Serialization;
using CraftStore.Web.Models;
using Microsoft.EntityFrameworkCore;

namespace CraftStore.Web.Data;

/// <summary>
/// Loads the standard 100-Product, 10-Category test/dev catalog from a checked-in JSON file and inserts whichever
/// Products are missing (matched by id), so it is safe to run on every startup. Follows the same dev-startup
/// precedent as <see cref="DevStaffSeeder"/> rather than the model's HasData seed (see <see cref="SeedData"/> for
/// why): this is large, generated test/dev data, not the kind of thing that belongs permanently in migration
/// history. The catalog's ten Categories ARE seeded via HasData (see <see cref="SeedData"/>) since they keep fixed,
/// hand-picked ids; only the 100 Products come from this seeder.
/// </summary>
public static class ProductCatalogSeeder
{
    private const string ResourceName = "CraftStore.Web.Data.Catalog.standard-catalog.json";

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true
    };

    /// <summary>Adds whichever standard-catalog Products are missing (matched by id); safe to run on every startup.</summary>
    public static async Task EnsureSeededAsync(CraftStoreDbContext db, ILogger logger)
    {
        // A non-relational provider (the in-memory one used by tests) has no migrations: create it (with the
        // model's Category seed) first.
        if (!db.Database.IsRelational())
            await db.Database.EnsureCreatedAsync();

        // Before the first `dotnet ef database update` there is no Products table yet; don't crash the dev host over it.
        if (db.Database.IsRelational() && (await db.Database.GetPendingMigrationsAsync()).Any())
        {
            logger.LogWarning("Database has pending migrations; skipping standard catalog seeding. Run `dotnet ef database update`, then restart.");
            return;
        }

        var catalog = LoadCatalog();
        var existingIds = (await db.Products.Select(p => p.Id).ToListAsync()).ToHashSet();

        foreach (var entry in catalog)
        {
            if (existingIds.Contains(entry.Id))
                continue;

            db.Products.Add(new Product
            {
                Id = entry.Id,
                Name = entry.Name,
                Brand = entry.Brand,
                Description = entry.Description,
                Price = entry.Price,
                CategoryId = entry.CategoryId,
                Aisle = entry.Aisle,
                StockQuantity = entry.StockQuantity,
                Featured = entry.Featured
            });
        }

        await db.SaveChangesAsync();
    }

    /// <summary>Reads and deserializes the checked-in standard catalog JSON (embedded so the working directory never matters).</summary>
    public static IReadOnlyList<CatalogEntry> LoadCatalog()
    {
        var assembly = typeof(ProductCatalogSeeder).Assembly;
        using var stream = assembly.GetManifestResourceStream(ResourceName)
            ?? throw new InvalidOperationException($"Embedded resource '{ResourceName}' was not found in {assembly.FullName}.");

        var catalog = JsonSerializer.Deserialize<List<CatalogEntry>>(stream, JsonOptions)
            ?? throw new InvalidOperationException("The standard catalog JSON deserialized to null.");

        return catalog;
    }

    /// <summary>One row of the checked-in standard-catalog JSON file.</summary>
    public sealed record CatalogEntry(
        int Id,
        string Name,
        string Brand,
        string Description,
        decimal Price,
        [property: JsonPropertyName("categoryId")] int CategoryId,
        string Aisle,
        [property: JsonPropertyName("stockQuantity")] int StockQuantity,
        bool Featured);
}

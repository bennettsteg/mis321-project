using System.Reflection;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using CraftStore.Web.Models;
using CraftStore.Web.Services.Media;
using Microsoft.EntityFrameworkCore;

namespace CraftStore.Web.Data;

/// <summary>
/// Loads the standard 100-Product, 10-Category test/dev catalog from checked-in JSON, inserting Products missing by
/// id, so it's safe on every startup. A dev-startup seeder like <see cref="DevStaffSeeder"/>, not HasData, since
/// large generated data doesn't belong in migrations (see <see cref="SeedData"/>). The Categories ARE HasData-seeded
/// (fixed ids). Also generates 1-4 category-tinted SVG placeholder pictures per Product, exactly one primary (ADR
/// 0006, <see cref="Models.ProductImage"/>), via <see cref="IProductImageStore"/>, skipping Products that already
/// have pictures.
/// </summary>
public static class ProductCatalogSeeder
{
    private const string ResourceName = "CraftStore.Web.Data.Catalog.standard-catalog.json";
    private const int PlaceholderSize = 600;

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true
    };

    /// <summary>
    /// Adds missing standard-catalog Products (by id) and placeholder pictures for Products with none; safe on every
    /// startup.
    /// </summary>
    public static async Task EnsureSeededAsync(CraftStoreDbContext db, IProductImageStore imageStore, ILogger logger)
    {
        // Non-relational providers (in-memory, in tests) have no migrations, so create the database (with Category
        // seed) first.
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

        await EnsureImagesSeededAsync(db, imageStore);
    }

    /// <summary>Generates placeholder pictures for any Product that doesn't already have at least one.</summary>
    private static async Task EnsureImagesSeededAsync(CraftStoreDbContext db, IProductImageStore imageStore)
    {
        var allProducts = await db.Products.ToListAsync();
        var idsWithImages = (await db.ProductImages.Select(i => i.ProductId).ToListAsync()).ToHashSet();
        var productsNeedingImages = allProducts.Where(p => !idsWithImages.Contains(p.Id));

        foreach (var product in productsNeedingImages)
        {
            // Deterministic per Product (not System.Random), so picture counts are reproducible.
            var imageCount = 1 + new Random(product.Id).Next(4);

            for (var sortOrder = 0; sortOrder < imageCount; sortOrder++)
            {
                var svg = BuildPlaceholderSvg(product.Name, product.CategoryId, sortOrder);
                using var content = new MemoryStream(Encoding.UTF8.GetBytes(svg));
                var storageKey = await imageStore.SaveAsync(content, ".svg");

                db.ProductImages.Add(new ProductImage
                {
                    ProductId = product.Id,
                    StorageKey = storageKey,
                    IsPrimary = sortOrder == 0,
                    SortOrder = sortOrder,
                    AltText = product.Name,
                    Width = PlaceholderSize,
                    Height = PlaceholderSize
                });
            }
        }

        await db.SaveChangesAsync();
    }

    /// <summary>A small SVG placeholder tinted by the Product's Category, showing the Product's name.</summary>
    private static string BuildPlaceholderSvg(string productName, int categoryId, int sortOrder)
    {
        var fill = CategoryTintHex(categoryId, lightness: 42 + (sortOrder * 8));
        var label = System.Net.WebUtility.HtmlEncode(sortOrder == 0 ? productName : $"{productName} (view {sortOrder + 1})");

        return $"""
            <svg xmlns="http://www.w3.org/2000/svg" width="{PlaceholderSize}" height="{PlaceholderSize}" viewBox="0 0 {PlaceholderSize} {PlaceholderSize}">
              <rect width="{PlaceholderSize}" height="{PlaceholderSize}" fill="{fill}" />
              <text x="50%" y="50%" text-anchor="middle" dominant-baseline="middle" font-family="sans-serif" font-size="28" fill="#ffffff">{label}</text>
            </svg>
            """;
    }

    /// <summary>A distinct, deterministic tint per Category id (ten spread around the hue wheel).</summary>
    private static string CategoryTintHex(int categoryId, int lightness)
    {
        var hue = (categoryId - 1) * 36 % 360;
        return HslToHex(hue, saturation: 55, lightness: lightness);
    }

    private static string HslToHex(double hue, double saturation, double lightness)
    {
        var h = hue / 360.0;
        var s = saturation / 100.0;
        var l = lightness / 100.0;

        double r, g, b;
        if (s == 0)
        {
            r = g = b = l;
        }
        else
        {
            var q = l < 0.5 ? l * (1 + s) : l + s - l * s;
            var p = 2 * l - q;
            r = HueToRgb(p, q, h + 1.0 / 3);
            g = HueToRgb(p, q, h);
            b = HueToRgb(p, q, h - 1.0 / 3);
        }

        return $"#{ToByte(r):x2}{ToByte(g):x2}{ToByte(b):x2}";

        static byte ToByte(double channel) => (byte)Math.Round(Math.Clamp(channel, 0, 1) * 255);
    }

    private static double HueToRgb(double p, double q, double t)
    {
        if (t < 0) t += 1;
        if (t > 1) t -= 1;
        if (t < 1.0 / 6) return p + (q - p) * 6 * t;
        if (t < 1.0 / 2) return q;
        if (t < 2.0 / 3) return p + (q - p) * (2.0 / 3 - t) * 6;
        return p;
    }

    /// <summary>Reads the standard catalog JSON (embedded, so the working directory doesn't matter).</summary>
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

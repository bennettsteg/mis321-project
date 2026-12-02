using CraftStore.Web.Models;
using Microsoft.EntityFrameworkCore;

namespace CraftStore.Web.Data;

/// <summary>
/// Categories have fixed ids because the standard test catalog refers to them. Products are NOT seeded here: HasData
/// lands in migrations, which large generated test/dev data doesn't belong in. <see cref="ProductCatalogSeeder"/>
/// seeds them at startup.
/// </summary>
public static class SeedData
{
    public static void Apply(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Category>().HasData(
            new Category { Id = 1, Name = "Paint" },
            new Category { Id = 2, Name = "Yarn" },
            new Category { Id = 3, Name = "Fabric" },
            new Category { Id = 4, Name = "Beads & Jewelry" },
            new Category { Id = 5, Name = "Drawing & Sketching" },
            new Category { Id = 6, Name = "Paper & Scrapbooking" },
            new Category { Id = 7, Name = "Sewing Notions" },
            new Category { Id = 8, Name = "Candle & Soap Making" },
            new Category { Id = 9, Name = "Woodcraft" },
            new Category { Id = 10, Name = "Floral & Garden" }
        );

        // Staff are deliberately NOT seeded here (their public passwords would land in migrations); see
        // DevStaffSeeder.

        modelBuilder.Entity<PolicyDocument>().HasData(
            new PolicyDocument
            {
                Id = 1,
                Key = "returns",
                Title = "Return Policy",
                Content = "Items may be returned within 30 days of purchase with a receipt or order confirmation code, for a full refund to the original payment method. Cut fabric, opened paint, and clearance items are final sale."
            },
            new PolicyDocument
            {
                Id = 2,
                Key = "exchanges",
                Title = "Exchange Policy",
                Content = "Unopened, unused items may be exchanged within 30 days of purchase with a receipt or order confirmation code. No restocking fee applies to exchanges."
            }
        );
    }
}

using CraftStore.Api.Models;
using Microsoft.EntityFrameworkCore;

namespace CraftStore.Api.Data;

/// <summary>Stand-in catalog data so the storefront has something to browse before a real catalog exists.</summary>
public static class SeedData
{
    public static void Apply(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Category>().HasData(
            new Category { Id = 1, Name = "Paint" },
            new Category { Id = 2, Name = "Yarn" },
            new Category { Id = 3, Name = "Fabric" },
            new Category { Id = 4, Name = "Beads & Jewelry" }
        );

        modelBuilder.Entity<Product>().HasData(
            new { Id = 1, Name = "Acrylic Paint Set (12 Colors)", Price = 12.99m, CategoryId = 1, Aisle = "Aisle 5", StockQuantity = 24 },
            new { Id = 2, Name = "Watercolor Tube Set", Price = 24.50m, CategoryId = 1, Aisle = "Aisle 5", StockQuantity = 10 },
            new { Id = 3, Name = "Paint Brush Variety Pack", Price = 9.75m, CategoryId = 1, Aisle = "Aisle 5", StockQuantity = 40 },
            new { Id = 4, Name = "Wool Yarn Skein - Cream", Price = 6.00m, CategoryId = 2, Aisle = "Aisle 2", StockQuantity = 60 },
            new { Id = 5, Name = "Cotton Yarn Skein - Blue", Price = 8.25m, CategoryId = 2, Aisle = "Aisle 2", StockQuantity = 0 },
            new { Id = 6, Name = "Chunky Knit Yarn - Grey", Price = 14.00m, CategoryId = 2, Aisle = "Aisle 2", StockQuantity = 18 },
            new { Id = 7, Name = "Cotton Fabric Bundle (5 yd)", Price = 29.99m, CategoryId = 3, Aisle = "Aisle 8", StockQuantity = 15 },
            new { Id = 8, Name = "Felt Sheets (Assorted Colors)", Price = 5.50m, CategoryId = 3, Aisle = "Aisle 8", StockQuantity = 50 },
            new { Id = 9, Name = "Glass Bead Assortment", Price = 11.25m, CategoryId = 4, Aisle = "Aisle 11", StockQuantity = 33 },
            new { Id = 10, Name = "Jewelry Wire Spool", Price = 7.00m, CategoryId = 4, Aisle = "Aisle 11", StockQuantity = 0 }
        );
    }
}

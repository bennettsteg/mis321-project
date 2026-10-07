using CraftStore.Web.Models;
using Microsoft.EntityFrameworkCore;

namespace CraftStore.Web.Data;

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

        // Dev/test-only Staff accounts (Staff have no registration flow): a Manager ("Manager123!") and a Cashier ("Cashier123!").
        modelBuilder.Entity<Staff>().HasData(
            new Staff
            {
                Id = 1,
                Email = "manager@craftstore.test",
                PasswordHash = "$2a$11$oyhC50Ge5x8J1IcB9gbIKeBxSVP/my/8rr1.EDASPoacpBEY0DK8y",
                Role = StaffRole.Manager
            },
            new Staff
            {
                Id = 2,
                Email = "cashier@craftstore.test",
                PasswordHash = "$2a$11$5dioioBf8yupp6Z0tuWhW.GBIF3NgCQFpqOpPGxjrIODiqXMKHifi",
                Role = StaffRole.Cashier
            }
        );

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

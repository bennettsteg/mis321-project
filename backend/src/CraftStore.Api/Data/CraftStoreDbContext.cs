using CraftStore.Api.Models;
using Microsoft.EntityFrameworkCore;

namespace CraftStore.Api.Data;

public class CraftStoreDbContext(DbContextOptions<CraftStoreDbContext> options) : DbContext(options)
{
    public DbSet<Category> Categories => Set<Category>();
    public DbSet<Product> Products => Set<Product>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Product>()
            .Property(p => p.Price)
            .HasPrecision(10, 2);

        modelBuilder.Entity<Product>()
            .HasOne(p => p.Category)
            .WithMany()
            .HasForeignKey(p => p.CategoryId);

        SeedData.Apply(modelBuilder);
    }
}

using CraftStore.Web.Models;
using Microsoft.EntityFrameworkCore;

namespace CraftStore.Web.Data;

public class CraftStoreDbContext(DbContextOptions<CraftStoreDbContext> options) : DbContext(options)
{
    public DbSet<Category> Categories => Set<Category>();
    public DbSet<Product> Products => Set<Product>();
    public DbSet<Customer> Customers => Set<Customer>();
    public DbSet<Staff> Staff => Set<Staff>();
    public DbSet<PolicyDocument> PolicyDocuments => Set<PolicyDocument>();
    public DbSet<Cart> Carts => Set<Cart>();
    public DbSet<CartItem> CartItems => Set<CartItem>();
    public DbSet<ProductImage> ProductImages => Set<ProductImage>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Product>()
            .Property(p => p.Price)
            .HasPrecision(10, 2);

        modelBuilder.Entity<Product>()
            .HasOne(p => p.Category)
            .WithMany()
            .HasForeignKey(p => p.CategoryId);

        modelBuilder.Entity<Customer>()
            .HasIndex(c => c.Email)
            .IsUnique();

        modelBuilder.Entity<Staff>()
            .HasIndex(s => s.Email)
            .IsUnique();

        modelBuilder.Entity<PolicyDocument>()
            .HasIndex(p => p.Key)
            .IsUnique();

        // One Cart per Customer, one per Guest token (a NULL on either side is not a duplicate).
        modelBuilder.Entity<Cart>(cart =>
        {
            cart.HasIndex(c => c.CustomerId).IsUnique();
            cart.HasIndex(c => c.GuestToken).IsUnique();
            cart.HasIndex(c => c.LastActivityUtc);
            cart.Property(c => c.GuestToken).HasMaxLength(64);

            cart.HasOne(c => c.Customer)
                .WithMany()
                .HasForeignKey(c => c.CustomerId)
                .OnDelete(DeleteBehavior.Cascade);

            cart.HasMany(c => c.Items)
                .WithOne(i => i.Cart)
                .HasForeignKey(i => i.CartId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<CartItem>(item =>
        {
            item.HasIndex(i => new { i.CartId, i.ProductId }).IsUnique();

            item.HasOne(i => i.Product)
                .WithMany()
                .HasForeignKey(i => i.ProductId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        // See ADR 0006. PrimaryOwner is a generated column (Product id when IsPrimary, otherwise NULL) that exists
        // only at the database layer - there is no CLR property for it. MySQL allows many NULLs in a unique index,
        // so this is how the database guarantees at most one Primary Image per Product.
        //
        // This is VIRTUAL (computed on read), not STORED, because ticket #15 verified against real MySQL that
        // InnoDB rejects a STORED generated column that reads a FK's own column (ProductId here) when that FK has
        // ON DELETE CASCADE: "Cannot add foreign key constraint" (errno 1215). A VIRTUAL generated column has no
        // such restriction and still supports a secondary unique index (MySQL 5.7+), so it gives the same guarantee
        // without blocking cascade delete. EF Core's InMemory provider (used by this repo's test suite) does not
        // evaluate computed columns or enforce this index; that guarantee can only be verified against real MySQL -
        // see MySqlProductImagePrimaryConstraintTests, which runs only when a MySQL connection is configured.
        modelBuilder.Entity<ProductImage>(image =>
        {
            image.HasOne(i => i.Product)
                .WithMany()
                .HasForeignKey(i => i.ProductId)
                .OnDelete(DeleteBehavior.Cascade);

            image.Property<int?>("PrimaryOwner")
                .HasComputedColumnSql("IF(IsPrimary, ProductId, NULL)", stored: false);

            image.HasIndex("PrimaryOwner").IsUnique();
        });

        SeedData.Apply(modelBuilder);
    }
}

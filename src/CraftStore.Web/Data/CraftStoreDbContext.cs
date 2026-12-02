using CraftStore.Web.Models;
using Microsoft.EntityFrameworkCore;

namespace CraftStore.Web.Data;

public class CraftStoreDbContext : DbContext
{
    // Used by DI for the plain context. Must stay the *only public* constructor: taking non-generic DbContextOptions
    // would be ambiguous with multiple AddDbContext<T> registrations (issue #43's chat contexts). The last one would
    // silently win, and EF Core would then throw "DbContextOptions passed to the X constructor must be a
    // DbContextOptions<X>".
    public CraftStoreDbContext(DbContextOptions<CraftStoreDbContext> options) : base(options)
    {
    }

    // Used by ChatStorefrontDbContext/ChatStaffPortalDbContext (issue #43), each passing its own
    // DbContextOptions<TDerived> for a read-only connection. Protected, so no DI ambiguity, and subclasses reuse
    // this model instead of duplicating OnModelCreating.
    protected CraftStoreDbContext(DbContextOptions options) : base(options)
    {
    }

    public DbSet<Category> Categories => Set<Category>();
    public DbSet<Product> Products => Set<Product>();
    public DbSet<Customer> Customers => Set<Customer>();
    public DbSet<Staff> Staff => Set<Staff>();
    public DbSet<PolicyDocument> PolicyDocuments => Set<PolicyDocument>();
    public DbSet<Cart> Carts => Set<Cart>();
    public DbSet<CartItem> CartItems => Set<CartItem>();
    public DbSet<ProductImage> ProductImages => Set<ProductImage>();
    public DbSet<Order> Orders => Set<Order>();
    public DbSet<OrderItem> OrderItems => Set<OrderItem>();
    public DbSet<Reorder> Reorders => Set<Reorder>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Product>()
            .Property(p => p.Price)
            .HasPrecision(10, 2);

        // Optimistic concurrency: stock UPDATEs add "WHERE StockQuantity = <value read>", so if two Checkouts buy
        // the last unit at once, the second save fails instead of overselling.
        modelBuilder.Entity<Product>()
            .Property(p => p.StockQuantity)
            .IsConcurrencyToken();

        // Optimistic concurrency on Product edits (see Product.Version): a stale Staff Portal edit fails instead of
        // overwriting a newer one.
        modelBuilder.Entity<Product>()
            .Property(p => p.Version)
            .IsConcurrencyToken();

        modelBuilder.Entity<Product>()
            .HasOne(p => p.Category)
            .WithMany()
            .HasForeignKey(p => p.CategoryId);

        modelBuilder.Entity<Customer>(customer =>
        {
            customer.HasIndex(c => c.Email).IsUnique();
            customer.Property(c => c.Name).HasMaxLength(100);
        });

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

        // ADR 0006: PrimaryOwner is a database-only generated column (Product id when IsPrimary, else NULL). MySQL
        // allows many NULLs in a unique index, so this guarantees at most one Primary Image per Product.
        // VIRTUAL, not STORED: ticket #15 verified that InnoDB rejects a STORED generated column reading a FK column
        // with ON DELETE CASCADE (ProductId; errno 1215 "Cannot add foreign key constraint"). VIRTUAL has no such
        // limit and still supports a unique index (MySQL 5.7+). EF InMemory (used by tests) doesn't enforce this;
        // only MySqlProductImagePrimaryConstraintTests verifies it, when a MySQL connection is configured.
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

        // At most one Pending Reorder per Product, enforced by the database as well as ReorderService. Same
        // technique as PrimaryOwner (ADR 0006): PendingProductId is a VIRTUAL generated column (Product id while
        // Pending, else NULL) with a unique index. InMemory doesn't enforce it (the code check does);
        // ReorderDatabaseTests verifies it on SQLite.
        modelBuilder.Entity<Reorder>(reorder =>
        {
            reorder.HasOne(r => r.Product)
                .WithMany()
                .HasForeignKey(r => r.ProductId)
                .OnDelete(DeleteBehavior.Restrict);

            reorder.HasIndex(r => new { r.ProductId, r.Status });
            reorder.Property(r => r.CreatedByEmail).HasMaxLength(256);
            reorder.Property(r => r.ResolvedByEmail).HasMaxLength(256);

            reorder.Property<int?>("PendingProductId")
                .HasComputedColumnSql($"IF(Status = {(int)ReorderStatus.Pending}, ProductId, NULL)", stored: false);
            reorder.HasIndex("PendingProductId").IsUnique();

            // Status is a concurrency token so two tracked updates can't both resolve the same Pending Reorder.
            reorder.Property(r => r.Status).IsConcurrencyToken();
        });

        // Orders are history: deleting a Customer keeps their Orders (CustomerId null), and a Product on any Order
        // cannot be deleted.
        modelBuilder.Entity<Order>(order =>
        {
            order.HasIndex(o => o.ConfirmationCode).IsUnique();
            order.HasIndex(o => o.CustomerId);
            order.Property(o => o.ConfirmationCode).HasMaxLength(16);
            order.Property(o => o.ContactEmail).HasMaxLength(256);
            order.Property(o => o.ShipName).HasMaxLength(100);
            order.Property(o => o.ShipAddressLine1).HasMaxLength(200);
            order.Property(o => o.ShipAddressLine2).HasMaxLength(200);
            order.Property(o => o.ShipCity).HasMaxLength(100);
            order.Property(o => o.ShipState).HasMaxLength(50);
            order.Property(o => o.ShipPostalCode).HasMaxLength(20);
            order.Property(o => o.PaymentCardLast4).HasMaxLength(4);
            order.Property(o => o.Subtotal).HasPrecision(10, 2);
            order.Property(o => o.ShippingFee).HasPrecision(10, 2);
            order.Property(o => o.Tax).HasPrecision(10, 2);
            order.Property(o => o.Total).HasPrecision(10, 2);

            order.HasOne(o => o.Customer)
                .WithMany()
                .HasForeignKey(o => o.CustomerId)
                .OnDelete(DeleteBehavior.SetNull);

            order.HasMany(o => o.Items)
                .WithOne(i => i.Order)
                .HasForeignKey(i => i.OrderId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<OrderItem>(item =>
        {
            item.Property(i => i.ProductName).HasMaxLength(200);
            item.Property(i => i.UnitPrice).HasPrecision(10, 2);
            item.Property(i => i.LineTotal).HasPrecision(10, 2);

            item.HasOne(i => i.Product)
                .WithMany()
                .HasForeignKey(i => i.ProductId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        SeedData.Apply(modelBuilder);
    }
}

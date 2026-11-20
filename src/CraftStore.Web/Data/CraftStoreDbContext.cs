using CraftStore.Web.Models;
using Microsoft.EntityFrameworkCore;

namespace CraftStore.Web.Data;

public class CraftStoreDbContext : DbContext
{
    // The strongly-typed constructor DI uses when building a plain CraftStoreDbContext directly (via
    // AddDbContext<CraftStoreDbContext>). This must stay the *only public* constructor: if it instead took the
    // non-generic DbContextOptions, DI would resolve that parameter by its declared (non-generic) type, which is
    // ambiguous the moment more than one AddDbContext<T> registration exists in the same container (as of issue
    // #43's ChatStorefrontDbContext/ChatStaffPortalDbContext) - the last-registered one would silently win for
    // every context whose constructor declares the non-generic type, and EF Core's own runtime check
    // ("DbContextOptions passed to the X constructor must be a DbContextOptions<X>") would then throw.
    public CraftStoreDbContext(DbContextOptions<CraftStoreDbContext> options) : base(options)
    {
    }

    // The constructor ChatStorefrontDbContext/ChatStaffPortalDbContext (issue #43) call instead: each passes its
    // own DbContextOptions<TDerived> (registered via AddDbContext<TDerived> against its own read-only MySQL
    // connection string), which only satisfies this protected, non-generic overload - never the public one above
    // - so there is no DI ambiguity, and both subclasses reuse this one model/schema instead of duplicating
    // OnModelCreating.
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

        // Optimistic concurrency on stock: EF adds "WHERE StockQuantity = <value we read>" to every stock UPDATE, so if
        // two Checkouts buy the last unit at the same moment, the second save fails instead of overselling.
        modelBuilder.Entity<Product>()
            .Property(p => p.StockQuantity)
            .IsConcurrencyToken();

        // Optimistic concurrency on Product edits (see Product.Version): a stale Staff Portal edit fails instead of
        // silently overwriting someone else's newer change.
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

        // A Product has at most one Pending Reorder, guaranteed by the database as well as by ReorderService. Same
        // technique as ProductImage.PrimaryOwner (ADR 0006): PendingProductId is a generated column - the Product id
        // while Pending, otherwise NULL - with a unique index, and MySQL allows any number of NULLs in a unique index.
        // VIRTUAL for the same reason as PrimaryOwner. The InMemory provider doesn't enforce it (the code check does);
        // ReorderDatabaseTests verifies it on SQLite, a real relational database.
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

        // Orders are history: deleting a Customer keeps their Orders (as Guest-like, CustomerId null), and a Product
        // that appears on any Order cannot be deleted out from under it.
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

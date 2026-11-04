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
    public DbSet<Order> Orders => Set<Order>();
    public DbSet<OrderItem> OrderItems => Set<OrderItem>();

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

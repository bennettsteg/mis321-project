using System.Globalization;
using CraftStore.Web.Contracts.Admin;
using CraftStore.Web.Data;
using CraftStore.Web.Models;
using CraftStore.Web.Services.Inventory;
using Microsoft.EntityFrameworkCore;

namespace CraftStore.Web.Services.Products;

/// <summary>The outcome of a Product edit.</summary>
public abstract record ProductEditResult
{
    public sealed record Saved(AdminProductDto Product) : ProductEditResult;
    public sealed record NotFound : ProductEditResult;

    /// <summary>The editor's copy was out of date (someone else saved first); nothing was written.</summary>
    public sealed record Conflict : ProductEditResult;

    /// <summary>Field errors keyed by request property name ("Price", "CategoryId").</summary>
    public sealed record Invalid(IReadOnlyDictionary<string, string> Errors) : ProductEditResult;
}

/// <summary>
/// Staff Portal Product maintenance (Manager only): list every Product, and edit its descriptive fields. There is no
/// create or delete (Order history references Products), and stock is never written here.
/// </summary>
public interface IProductAdminService
{
    Task<AdminProductListResponse> ListAsync();
    Task<AdminProductDto?> GetAsync(int productId);
    Task<ProductEditResult> UpdateAsync(int productId, ProductEditRequest request, string staffEmail);
}

public class ProductAdminService(CraftStoreDbContext db, ILogger<ProductAdminService> logger) : IProductAdminService
{
    public async Task<AdminProductListResponse> ListAsync()
    {
        var products = await db.Products
            .OrderBy(p => p.Name)
            .ThenBy(p => p.Id)
            .Select(p => new { Product = p, CategoryName = p.Category!.Name })
            .ToListAsync();
        var pending = await PendingReordersAsync(db.Reorders);

        var categories = await db.Categories
            .OrderBy(c => c.Name)
            .Select(c => new AdminCategoryDto(c.Id, c.Name))
            .ToListAsync();

        return new AdminProductListResponse(
            products.Select(row => ToDto(row.Product, row.CategoryName, pending.GetValueOrDefault(row.Product.Id))).ToList(),
            categories,
            LowStock.Threshold);
    }

    public async Task<AdminProductDto?> GetAsync(int productId)
    {
        var row = await db.Products.AsNoTracking()
            .Where(p => p.Id == productId)
            .Select(p => new { Product = p, CategoryName = p.Category!.Name })
            .SingleOrDefaultAsync();
        if (row is null)
            return null;

        var pending = await PendingReordersAsync(db.Reorders.Where(r => r.ProductId == productId));
        return ToDto(row.Product, row.CategoryName, pending.GetValueOrDefault(productId));
    }

    private static async Task<Dictionary<int, AdminPendingReorderDto>> PendingReordersAsync(IQueryable<Reorder> reorders) =>
        await reorders
            .Where(r => r.Status == ReorderStatus.Pending)
            .ToDictionaryAsync(r => r.ProductId, r => new AdminPendingReorderDto(r.Id, r.Quantity, r.CreatedAtUtc));

    public async Task<ProductEditResult> UpdateAsync(int productId, ProductEditRequest request, string staffEmail)
    {
        var errors = new Dictionary<string, string>();
        if (request.Price is { } price && decimal.Round(price, 2) != price)
            errors[nameof(ProductEditRequest.Price)] = "Price can have at most two decimal places (cents).";

        var categoryName = await db.Categories
            .Where(c => c.Id == request.CategoryId)
            .Select(c => c.Name)
            .SingleOrDefaultAsync();
        if (categoryName is null)
            errors[nameof(ProductEditRequest.CategoryId)] = "Choose one of the store's Categories.";

        var name = request.Name!.Trim();
        var description = request.Description!.Trim();
        var brand = request.Brand!.Trim();
        var aisle = request.Aisle!.Trim();
        foreach (var (field, value) in new[]
        {
            (nameof(ProductEditRequest.Name), name),
            (nameof(ProductEditRequest.Description), description),
            (nameof(ProductEditRequest.Brand), brand),
            (nameof(ProductEditRequest.Aisle), aisle)
        })
        {
            if (value.Length == 0)
                errors[field] = $"{field} is required.";
        }

        if (errors.Count > 0)
            return new ProductEditResult.Invalid(errors);

        // A stock change (a sale) can land between our read and our save; StockQuantity is a concurrency token too,
        // so that would fail the save even though nobody touched the edited fields. Retry once from a fresh read in
        // that case: the Version check below still refuses a genuinely stale edit.
        for (var attempt = 1; ; attempt++)
        {
            var product = await db.Products.SingleOrDefaultAsync(p => p.Id == productId);
            if (product is null)
                return new ProductEditResult.NotFound();
            if (product.Version != request.Version)
                return new ProductEditResult.Conflict();

            var changes = Apply(product, name, description, brand, request.Price!.Value, request.CategoryId!.Value, aisle, request.Featured);
            if (changes.Count == 0)
                return new ProductEditResult.Saved((await GetAsync(productId))!);

            product.Version++;
            try
            {
                await db.SaveChangesAsync();
            }
            catch (DbUpdateConcurrencyException) when (attempt == 1)
            {
                db.ChangeTracker.Clear();
                continue;
            }
            catch (DbUpdateConcurrencyException)
            {
                db.ChangeTracker.Clear();
                return new ProductEditResult.Conflict();
            }

            // The audit trail for Product edits is this application log line (no database audit table - see the spec).
            logger.LogInformation(
                "Product {ProductId} edited by {StaffEmail}: {Changes}",
                product.Id, staffEmail, string.Join("; ", changes));

            return new ProductEditResult.Saved((await GetAsync(productId))!);
        }
    }

    /// <summary>Copies the edited values onto the Product and describes each field that actually changed.</summary>
    private static List<string> Apply(
        Product product, string name, string description, string brand, decimal price, int categoryId, string aisle, bool featured)
    {
        var changes = new List<string>();

        void Change<T>(string field, T oldValue, T newValue, Action<T> set)
        {
            if (EqualityComparer<T>.Default.Equals(oldValue, newValue))
                return;
            changes.Add($"{field}: {Show(oldValue)} -> {Show(newValue)}");
            set(newValue);
        }

        Change(nameof(Product.Name), product.Name, name, v => product.Name = v);
        Change(nameof(Product.Description), product.Description, description, v => product.Description = v);
        Change(nameof(Product.Brand), product.Brand, brand, v => product.Brand = v);
        Change(nameof(Product.Price), product.Price, price, v => product.Price = v);
        Change(nameof(Product.CategoryId), product.CategoryId, categoryId, v => product.CategoryId = v);
        Change(nameof(Product.Aisle), product.Aisle, aisle, v => product.Aisle = v);
        Change(nameof(Product.Featured), product.Featured, featured, v => product.Featured = v);

        return changes;
    }

    private static string Show<T>(T value) => value switch
    {
        string text => $"\"{text}\"",
        decimal money => money.ToString("0.00", CultureInfo.InvariantCulture),
        _ => Convert.ToString(value, CultureInfo.InvariantCulture) ?? ""
    };

    private static AdminProductDto ToDto(Product p, string categoryName, AdminPendingReorderDto? pendingReorder) => new(
        p.Id, p.Name, p.Description, p.Brand, p.Price, p.CategoryId, categoryName, p.Aisle, p.Featured,
        p.StockQuantity, LowStock.LevelOf(p.StockQuantity).ToString(), p.Version,
        pendingReorder, ReorderService.SuggestedQuantity(p.StockQuantity));
}

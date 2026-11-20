using System.ComponentModel.DataAnnotations;

namespace CraftStore.Web.Contracts.Admin;

/// <summary>
/// A Product as the Staff Portal Products page lists it. Stock is shown but never edited through this page; it changes
/// through sales and Reorders.
/// </summary>
public record AdminProductDto(
    int Id,
    string Name,
    string Description,
    string Brand,
    decimal Price,
    int CategoryId,
    string CategoryName,
    string Aisle,
    bool Featured,
    int StockQuantity,
    string StockLevel,
    int Version,
    AdminPendingReorderDto? PendingReorder,
    int SuggestedReorderQuantity);

/// <summary>The Product's one Pending Reorder ("Reorder pending: N units"), if it has one.</summary>
public record AdminPendingReorderDto(int Id, int Quantity, DateTime CreatedAtUtc);

public record ReorderCreateRequest
{
    [Required(ErrorMessage = "Quantity is required.")]
    [Range(1, 10_000, ErrorMessage = "Quantity must be between 1 and 10,000 units.")]
    public int? Quantity { get; init; }
}

public record AdminCategoryDto(int Id, string Name);

public record AdminProductListResponse(
    IReadOnlyList<AdminProductDto> Products,
    IReadOnlyList<AdminCategoryDto> Categories,
    int LowStockThreshold);

/// <summary>
/// The editable fields of a Product, plus the <see cref="Version"/> the editor started from. There is deliberately no
/// stock field: stock only changes through sales and Reorders, so a stock value in the body is simply ignored.
/// </summary>
public record ProductEditRequest
{
    public const int NameMaxLength = 200;   // matches OrderItem.ProductName, which copies it at purchase
    public const int BrandMaxLength = 100;
    public const int DescriptionMaxLength = 2000;
    public const int AisleMaxLength = 50;
    public const double MinPrice = 0.01;
    public const double MaxPrice = 10000;

    [Required(ErrorMessage = "Name is required.")]
    [StringLength(NameMaxLength, ErrorMessage = "Name must be 200 characters or fewer.")]
    public string? Name { get; init; }

    [Required(ErrorMessage = "Description is required.")]
    [StringLength(DescriptionMaxLength, ErrorMessage = "Description must be 2000 characters or fewer.")]
    public string? Description { get; init; }

    [Required(ErrorMessage = "Brand is required.")]
    [StringLength(BrandMaxLength, ErrorMessage = "Brand must be 100 characters or fewer.")]
    public string? Brand { get; init; }

    [Required(ErrorMessage = "Price is required.")]
    [Range(MinPrice, MaxPrice, ErrorMessage = "Price must be between $0.01 and $10,000.00.")]
    public decimal? Price { get; init; }

    [Required(ErrorMessage = "Category is required.")]
    public int? CategoryId { get; init; }

    [Required(ErrorMessage = "Aisle is required.")]
    [StringLength(AisleMaxLength, ErrorMessage = "Aisle must be 50 characters or fewer.")]
    public string? Aisle { get; init; }

    public bool Featured { get; init; }

    [Required(ErrorMessage = "Version is required.")]
    public int? Version { get; init; }
}

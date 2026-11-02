namespace CraftStore.Web.Contracts;

/// <summary>
/// Everything the Product Detail Page (see GLOSSARY.md) needs for one Product: every picture in gallery order
/// (Primary Image first - see ADR 0006 and <see cref="CraftStore.Web.Services.ProductImageGallery"/>), not just the
/// Primary Image the catalog card/<see cref="ProductDto"/> uses.
/// </summary>
public record ProductDetailDto(
    int Id,
    string Name,
    string Brand,
    decimal Price,
    string Description,
    int CategoryId,
    string CategoryName,
    string Aisle,
    bool InStock,
    int StockQuantity,
    IReadOnlyList<ProductImageDto> Images
);

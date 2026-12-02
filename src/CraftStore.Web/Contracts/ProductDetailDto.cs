namespace CraftStore.Web.Contracts;

/// <summary>
/// Product Detail Page (see GLOSSARY.md) data: every picture in gallery order (Primary Image first - ADR 0006,
/// <see cref="CraftStore.Web.Services.ProductImageGallery"/>), unlike <see cref="ProductDto"/>, which has only the
/// Primary.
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

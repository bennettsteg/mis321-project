using CraftStore.Web.Contracts;

namespace CraftStore.Web.Services;

public interface IProductCatalogService
{
    Task<ProductSearchResult> GetProductsAsync(ProductFilter filter);
    Task<IReadOnlyList<CategoryDto>> GetCategoriesAsync();

    /// <summary>Product Detail Page data (GLOSSARY.md), or null if no such Product.</summary>
    Task<ProductDetailDto?> GetProductByIdAsync(int id);

    /// <summary>Landing Page Featured Products (GLOSSARY.md), ordered by id.</summary>
    Task<IReadOnlyList<ProductDto>> GetFeaturedProductsAsync();
}

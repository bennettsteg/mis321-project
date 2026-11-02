using CraftStore.Web.Contracts;

namespace CraftStore.Web.Services;

public interface IProductCatalogService
{
    Task<ProductSearchResult> GetProductsAsync(ProductFilter filter);
    Task<IReadOnlyList<CategoryDto>> GetCategoriesAsync();

    /// <summary>The Product Detail Page's data for one Product (see GLOSSARY.md), or null if no Product has this id.</summary>
    Task<ProductDetailDto?> GetProductByIdAsync(int id);

    /// <summary>The Landing Page's Featured Products row (see GLOSSARY.md): Products flagged Featured, ordered by id.</summary>
    Task<IReadOnlyList<ProductDto>> GetFeaturedProductsAsync();
}

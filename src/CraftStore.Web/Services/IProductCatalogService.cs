using CraftStore.Web.Contracts;

namespace CraftStore.Web.Services;

public interface IProductCatalogService
{
    Task<ProductSearchResult> GetProductsAsync(ProductFilter filter);
    Task<IReadOnlyList<CategoryDto>> GetCategoriesAsync();

    /// <summary>The Product Detail Page's data for one Product (see GLOSSARY.md), or null if no Product has this id.</summary>
    Task<ProductDetailDto?> GetProductByIdAsync(int id);
}

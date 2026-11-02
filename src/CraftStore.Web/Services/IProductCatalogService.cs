using CraftStore.Web.Contracts;

namespace CraftStore.Web.Services;

public interface IProductCatalogService
{
    Task<ProductSearchResult> GetProductsAsync(ProductFilter filter);
    Task<IReadOnlyList<CategoryDto>> GetCategoriesAsync();
}

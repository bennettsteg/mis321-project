using CraftStore.Web.Contracts;

namespace CraftStore.Web.Services;

public interface IProductCatalogService
{
    Task<IReadOnlyList<ProductDto>> GetProductsAsync(ProductFilter filter);
    Task<IReadOnlyList<CategoryDto>> GetCategoriesAsync();
}

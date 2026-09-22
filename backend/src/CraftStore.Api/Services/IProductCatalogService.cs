using CraftStore.Api.Contracts;

namespace CraftStore.Api.Services;

public interface IProductCatalogService
{
    Task<IReadOnlyList<ProductDto>> GetProductsAsync(ProductFilter filter);
    Task<IReadOnlyList<CategoryDto>> GetCategoriesAsync();
}

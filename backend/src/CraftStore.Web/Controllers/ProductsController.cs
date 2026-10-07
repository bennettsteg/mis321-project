using CraftStore.Web.Contracts;
using CraftStore.Web.Services;
using Microsoft.AspNetCore.Mvc;

namespace CraftStore.Web.Controllers;

[ApiController]
[Route("api/products")]
public class ProductsController(IProductCatalogService catalogService) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<ProductDto>>> GetProducts(
        [FromQuery] int? categoryId,
        [FromQuery] decimal? minPrice,
        [FromQuery] decimal? maxPrice,
        [FromQuery] bool inStockOnly = false)
    {
        var filter = new ProductFilter
        {
            CategoryId = categoryId,
            MinPrice = minPrice,
            MaxPrice = maxPrice,
            InStockOnly = inStockOnly
        };

        var products = await catalogService.GetProductsAsync(filter);
        return Ok(products);
    }

    [HttpGet("categories")]
    public async Task<ActionResult<IReadOnlyList<CategoryDto>>> GetCategories()
    {
        var categories = await catalogService.GetCategoriesAsync();
        return Ok(categories);
    }
}

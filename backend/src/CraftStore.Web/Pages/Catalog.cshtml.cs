using CraftStore.Web.Contracts;
using CraftStore.Web.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace CraftStore.Web.Pages;

public class CatalogModel(IProductCatalogService catalogService) : PageModel
{
    [BindProperty(SupportsGet = true)] public int? CategoryId { get; set; }
    [BindProperty(SupportsGet = true)] public decimal? MinPrice { get; set; }
    [BindProperty(SupportsGet = true)] public decimal? MaxPrice { get; set; }
    [BindProperty(SupportsGet = true)] public bool InStockOnly { get; set; }

    public IReadOnlyList<CategoryDto> Categories { get; private set; } = [];
    public IReadOnlyList<ProductDto> Products { get; private set; } = [];

    public async Task OnGetAsync()
    {
        var filter = new ProductFilter
        {
            CategoryId = CategoryId,
            MinPrice = MinPrice,
            MaxPrice = MaxPrice,
            InStockOnly = InStockOnly
        };

        Categories = await catalogService.GetCategoriesAsync();
        Products = await catalogService.GetProductsAsync(filter);
    }
}

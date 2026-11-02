using CraftStore.Web.Contracts;
using CraftStore.Web.Services;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace CraftStore.Web.Pages;

public class IndexModel(IProductCatalogService catalogService) : PageModel
{
    public IReadOnlyList<CategoryDto> Categories { get; private set; } = [];
    public IReadOnlyList<ProductDto> FeaturedProducts { get; private set; } = [];

    public async Task OnGetAsync()
    {
        Categories = await catalogService.GetCategoriesAsync();
        FeaturedProducts = await catalogService.GetFeaturedProductsAsync();
    }
}

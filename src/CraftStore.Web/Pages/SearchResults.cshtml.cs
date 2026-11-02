using CraftStore.Web.Contracts;
using CraftStore.Web.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace CraftStore.Web.Pages;

/// <summary>The Search Results Page (see GLOSSARY.md): search text plus a filter sidebar over the catalog.</summary>
public class SearchResultsModel(IProductCatalogService catalogService) : PageModel
{
    [BindProperty(SupportsGet = true)] public string? SearchText { get; set; }
    [BindProperty(SupportsGet = true)] public int? CategoryId { get; set; }
    [BindProperty(SupportsGet = true)] public decimal? MinPrice { get; set; }
    [BindProperty(SupportsGet = true)] public decimal? MaxPrice { get; set; }
    [BindProperty(SupportsGet = true)] public bool InStockOnly { get; set; }

    public IReadOnlyList<CategoryDto> Categories { get; private set; } = [];
    public IReadOnlyList<ProductDto> Products { get; private set; } = [];
    public int TotalCount { get; private set; }

    public async Task OnGetAsync()
    {
        var filter = new ProductFilter
        {
            SearchText = SearchText,
            CategoryId = CategoryId,
            MinPrice = MinPrice,
            MaxPrice = MaxPrice,
            InStockOnly = InStockOnly
        };

        Categories = await catalogService.GetCategoriesAsync();

        var result = await catalogService.GetProductsAsync(filter);
        Products = result.Items;
        TotalCount = result.TotalCount;
    }
}

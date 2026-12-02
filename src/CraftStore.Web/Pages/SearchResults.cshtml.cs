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
    [BindProperty(SupportsGet = true)] public ProductSortOption Sort { get; set; } = ProductSortOption.Featured;

    /// <summary>
    /// 1-based "page" query value. Uses <see cref="FromQueryAttribute"/>, not <c>[BindProperty(SupportsGet =
    /// true)]</c>: Razor Pages sets its own route value named "page", and [BindProperty] checks Route before Query,
    /// so it would always bind that instead. Named <c>PageNumber</c> to avoid hiding <see cref="PageModel.Page"/>.
    /// Non-numeric values leave the default 1; out-of-range is clamped in <see cref="OnGetAsync"/>.
    /// </summary>
    [FromQuery(Name = "page")] public int PageNumber { get; set; } = 1;

    public IReadOnlyList<CategoryDto> Categories { get; private set; } = [];
    public IReadOnlyList<ProductDto> Products { get; private set; } = [];
    public int TotalCount { get; private set; }
    public int TotalPages { get; private set; }

    /// <summary>The page actually served (<see cref="PageNumber"/> clamped); marks the active link.</summary>
    public int CurrentPage { get; private set; }

    public async Task OnGetAsync()
    {
        var filter = new ProductFilter
        {
            SearchText = SearchText,
            CategoryId = CategoryId,
            MinPrice = MinPrice,
            MaxPrice = MaxPrice,
            InStockOnly = InStockOnly,
            Sort = Sort,
            Page = PageNumber
        };

        Categories = await catalogService.GetCategoriesAsync();

        var result = await catalogService.GetProductsAsync(filter);
        Products = result.Items;
        TotalCount = result.TotalCount;
        TotalPages = Paging.TotalPages(TotalCount);
        CurrentPage = Paging.ClampPage(PageNumber, TotalCount);
    }

    /// <summary>
    /// Href for a page link: current search, filters and sort plus the page. Built by hand because
    /// <c>asp-all-route-data</c> drops a "page" value, treating it as the page selector (see
    /// <see cref="PageNumber"/>). Default values are omitted for clean links.
    /// </summary>
    public string PageLinkHref(int page)
    {
        var query = new List<string> { $"page={page}" };

        if (!string.IsNullOrWhiteSpace(SearchText)) query.Add($"searchText={Uri.EscapeDataString(SearchText)}");
        if (CategoryId is int categoryId) query.Add($"categoryId={categoryId}");
        if (MinPrice is decimal minPrice) query.Add($"minPrice={minPrice.ToString(System.Globalization.CultureInfo.InvariantCulture)}");
        if (MaxPrice is decimal maxPrice) query.Add($"maxPrice={maxPrice.ToString(System.Globalization.CultureInfo.InvariantCulture)}");
        if (InStockOnly) query.Add("inStockOnly=true");
        if (Sort != ProductSortOption.Featured) query.Add($"sort={Sort}");

        return "/SearchResults?" + string.Join("&", query);
    }
}

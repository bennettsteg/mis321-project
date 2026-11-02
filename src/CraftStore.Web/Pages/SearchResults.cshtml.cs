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
    /// 1-based, bound from the "page" query string via <see cref="FromQueryAttribute"/> rather than the usual
    /// <c>[BindProperty(SupportsGet = true)]</c>: Razor Pages populates an ambient route value also named "page"
    /// (used internally to select which Razor Page handles the request), and the composite value provider behind
    /// <c>[BindProperty]</c> checks Route before Query - so it silently binds that ambient value (never an int)
    /// instead of the real query value every time. <c>[FromQuery]</c> pins the source to the query string only,
    /// sidestepping the collision. Named <c>PageNumber</c>, not <c>Page</c>, to avoid also hiding the inherited
    /// <see cref="PageModel.Page"/> result-factory method.
    /// A non-numeric value fails model binding silently and leaves this at its default (1) rather than throwing;
    /// an out-of-range value is clamped in <see cref="OnGetAsync"/>.
    /// </summary>
    [FromQuery(Name = "page")] public int PageNumber { get; set; } = 1;

    public IReadOnlyList<CategoryDto> Categories { get; private set; } = [];
    public IReadOnlyList<ProductDto> Products { get; private set; } = [];
    public int TotalCount { get; private set; }
    public int TotalPages { get; private set; }

    /// <summary>The page actually served - <see cref="PageNumber"/> clamped into range - marks the active page link.</summary>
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
    /// The href for a numbered page link: the current search text, filters, and sort, plus the target page. Built
    /// by hand (not via <c>asp-all-route-data</c>) because that tag helper's <c>asp-page</c> companion treats a
    /// "page" route value as its own page-selection ambient value and drops it from the generated URL entirely -
    /// the same collision <see cref="PageNumber"/>'s doc comment explains on the inbound side. Omits a key
    /// entirely when its value is the default, so links stay clean and filter-form submissions (which carry no
    /// "page" field) naturally reset to page one.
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

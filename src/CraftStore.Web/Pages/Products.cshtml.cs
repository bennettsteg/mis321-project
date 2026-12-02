using CraftStore.Web.Contracts;
using CraftStore.Web.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace CraftStore.Web.Pages;

/// <summary>Product Detail Page (GLOSSARY.md): gallery, description, stock and buy box.</summary>
public class ProductsModel(IProductCatalogService catalogService) : PageModel
{
    /// <summary>How many other Products to show in the "More in this Category" row.</summary>
    private const int MoreInCategoryCount = 8;

    public ProductDetailDto Product { get; private set; } = null!;

    /// <summary>
    /// The large picture, set by ?image= (no-JS thumbnail links, ADR 0005). Always a valid index into
    /// <see cref="ProductDetailDto.Images"/>, or 0 if none.
    /// </summary>
    public int SelectedImageIndex { get; private set; }

    public IReadOnlyList<ProductDto> MoreInCategory { get; private set; } = [];

    public async Task<IActionResult> OnGetAsync(int id, int? image)
    {
        var product = await catalogService.GetProductByIdAsync(id);
        if (product is null)
            return NotFound();

        Product = product;
        SelectedImageIndex = image is int i && i >= 0 && i < product.Images.Count ? i : 0;

        var more = await catalogService.GetProductsAsync(new ProductFilter { CategoryId = product.CategoryId });
        MoreInCategory = more.Items.Where(p => p.Id != id).Take(MoreInCategoryCount).ToList();

        return Page();
    }
}

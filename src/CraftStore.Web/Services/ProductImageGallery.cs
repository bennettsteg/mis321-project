using CraftStore.Web.Models;

namespace CraftStore.Web.Services;

/// <summary>
/// The gallery ordering rule for a Product's pictures (ADR 0006): the Primary Image first, then <c>SortOrder</c>,
/// then <c>Id</c>. Shared here so every page that shows a Product's pictures - the catalog card today, the Product
/// Detail Page and Landing Page later (tickets #19/#20) - calls this instead of duplicating the rule inline.
/// </summary>
public static class ProductImageGallery
{
    public static IOrderedEnumerable<ProductImage> OrderForGallery(this IEnumerable<ProductImage> images) =>
        images
            .OrderByDescending(i => i.IsPrimary)
            .ThenBy(i => i.SortOrder)
            .ThenBy(i => i.Id);

    public static IOrderedQueryable<ProductImage> OrderForGallery(this IQueryable<ProductImage> images) =>
        images
            .OrderByDescending(i => i.IsPrimary)
            .ThenBy(i => i.SortOrder)
            .ThenBy(i => i.Id);
}

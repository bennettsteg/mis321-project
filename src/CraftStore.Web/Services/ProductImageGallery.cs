using CraftStore.Web.Models;

namespace CraftStore.Web.Services;

/// <summary>
/// Picture order (ADR 0006): Primary Image first, then <c>SortOrder</c>, then <c>Id</c>. Shared by every page that
/// shows Product pictures (tickets #19/#20).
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

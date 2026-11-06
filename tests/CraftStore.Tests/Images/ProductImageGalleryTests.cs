using CraftStore.Web.Models;
using CraftStore.Web.Services;

namespace CraftStore.Tests;

/// <summary>
/// The gallery ordering rule from ADR 0006 - Primary Image first, then SortOrder, then Id - lives in one reusable
/// place so pages (the Search Results/Catalog card today, the Product Detail Page and Landing Page later) never
/// duplicate it inline.
/// </summary>
public class ProductImageGalleryTests
{
    private static ProductImage Image(int id, bool isPrimary, int sortOrder) =>
        new() { Id = id, ProductId = 1, IsPrimary = isPrimary, SortOrder = sortOrder, StorageKey = $"{id}.svg", AltText = "x" };

    [Fact]
    public void OrderForGallery_PutsThePrimaryImageFirstRegardlessOfSortOrder()
    {
        var images = new[]
        {
            Image(id: 1, isPrimary: false, sortOrder: 0),
            Image(id: 2, isPrimary: true, sortOrder: 5)
        };

        var ordered = images.OrderForGallery().ToList();

        Assert.Equal(2, ordered[0].Id);
        Assert.Equal(1, ordered[1].Id);
    }

    [Fact]
    public void OrderForGallery_AmongNonPrimaryImages_OrdersBySortOrderThenId()
    {
        var images = new[]
        {
            Image(id: 3, isPrimary: false, sortOrder: 1),
            Image(id: 2, isPrimary: false, sortOrder: 1),
            Image(id: 1, isPrimary: false, sortOrder: 0)
        };

        var ordered = images.OrderForGallery().Select(i => i.Id).ToList();

        Assert.Equal(new[] { 1, 2, 3 }, ordered);
    }
}

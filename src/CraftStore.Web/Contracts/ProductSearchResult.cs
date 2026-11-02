namespace CraftStore.Web.Contracts;

/// <summary>
/// A page of catalog search results. <see cref="TotalCount"/> is always the total number of Products matching the
/// filter, not the number of items in <see cref="Items"/> — ticket #17's pagination relies on that distinction.
/// </summary>
public record ProductSearchResult(IReadOnlyList<ProductDto> Items, int TotalCount);

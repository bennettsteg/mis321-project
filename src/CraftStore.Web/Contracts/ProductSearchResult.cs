namespace CraftStore.Web.Contracts;

/// <summary>
/// A page of search results. <see cref="TotalCount"/> counts all matches, not <see cref="Items"/> - pagination
/// (ticket #17) relies on this.
/// </summary>
public record ProductSearchResult(IReadOnlyList<ProductDto> Items, int TotalCount);

namespace CraftStore.Web.Contracts;

/// <summary>
/// Search Results Page sort options (ticket #17), bound by name from the "sort" query parameter (e.g.
/// "PriceLowToHigh"). Unrecognized or missing means <see cref="Featured"/>.
/// </summary>
public enum ProductSortOption
{
    Featured,
    PriceLowToHigh,
    PriceHighToLow,
    NameAToZ
}

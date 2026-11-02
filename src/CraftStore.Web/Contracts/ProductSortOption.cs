namespace CraftStore.Web.Contracts;

/// <summary>
/// Sort options for the Search Results Page (ticket #17). Binds from the "sort" query-string parameter by name
/// (e.g. "PriceLowToHigh"); an unrecognized or missing value falls back to the enum default, <see cref="Featured"/>.
/// </summary>
public enum ProductSortOption
{
    Featured,
    PriceLowToHigh,
    PriceHighToLow,
    NameAToZ
}

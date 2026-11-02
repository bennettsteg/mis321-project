namespace CraftStore.Web.Contracts;

public class ProductFilter
{
    /// <summary>Case-insensitive substring match against Product name, brand, description, and Category name.</summary>
    public string? SearchText { get; set; }
    public int? CategoryId { get; set; }
    public decimal? MinPrice { get; set; }
    public decimal? MaxPrice { get; set; }
    public bool InStockOnly { get; set; }

    public ProductSortOption Sort { get; set; } = ProductSortOption.Featured;

    /// <summary>1-based. Out-of-range or non-positive values are clamped by <see cref="Paging"/>, never thrown on.</summary>
    public int Page { get; set; } = 1;
}

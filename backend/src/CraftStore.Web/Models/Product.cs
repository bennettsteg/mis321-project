namespace CraftStore.Web.Models;

public class Product
{
    public int Id { get; set; }
    public required string Name { get; set; }
    public decimal Price { get; set; }

    public int CategoryId { get; set; }
    public Category? Category { get; set; }

    /// <summary>Physical in-store location, e.g. "Aisle 5" - see CONTEXT.md.</summary>
    public required string Aisle { get; set; }

    public int StockQuantity { get; set; }
    public bool InStock => StockQuantity > 0;
}

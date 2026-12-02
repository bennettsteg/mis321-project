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

    public required string Description { get; set; }
    public required string Brand { get; set; }

    /// <summary>Whether this Product appears in the Landing Page's Featured Products row (see GLOSSARY.md).</summary>
    public bool Featured { get; set; }

    /// <summary>
    /// Incremented on each Staff Portal edit and used as a concurrency token, so edits from an older copy are
    /// refused. Stock changes don't touch it, since stock isn't in the edit form.
    /// </summary>
    public int Version { get; set; }
}

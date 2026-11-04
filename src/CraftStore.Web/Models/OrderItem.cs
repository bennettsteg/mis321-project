namespace CraftStore.Web.Models;

/// <summary>
/// A line in an Order. Name and price are copies taken at purchase time (a CartItem, by contrast, always reads
/// the Product's current price), so the Order reads the same forever.
/// </summary>
public class OrderItem
{
    public int Id { get; set; }

    public int OrderId { get; set; }
    public Order? Order { get; set; }

    public int ProductId { get; set; }
    public Product? Product { get; set; }

    public required string ProductName { get; set; }
    public decimal UnitPrice { get; set; }
    public int Quantity { get; set; }
    public decimal LineTotal { get; set; }
}

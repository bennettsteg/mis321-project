namespace CraftStore.Web.Models;

/// <summary>A line in an Order. <see cref="UnitPrice"/> is the Product's Price at the moment of purchase.</summary>
public class OrderLine
{
    public int Id { get; set; }

    public int OrderId { get; set; }
    public Order? Order { get; set; }

    public int ProductId { get; set; }
    public Product? Product { get; set; }

    public int Quantity { get; set; }
    public decimal UnitPrice { get; set; }
}

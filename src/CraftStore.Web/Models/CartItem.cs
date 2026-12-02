namespace CraftStore.Web.Models;

/// <summary>
/// Stores only Product and quantity; price and stock are read fresh at display and Checkout, so never stale.
/// </summary>
public class CartItem
{
    public int Id { get; set; }

    public int CartId { get; set; }
    public Cart? Cart { get; set; }

    public int ProductId { get; set; }
    public Product? Product { get; set; }

    public int Quantity { get; set; }
}

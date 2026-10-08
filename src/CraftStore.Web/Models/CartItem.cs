namespace CraftStore.Web.Models;

/// <summary>
/// A line in a Cart. Stores only the Product and the quantity: price and stock are read fresh from the
/// Product whenever the Cart is displayed (and at Checkout), so a Cart can never hold a stale price.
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

namespace CraftStore.Web.Services.Carts;

/// <summary>
/// Cart storage behind an interface so it can change later. Quantities never exceed available stock, and
/// every view reads Product price and stock fresh.
/// </summary>
public interface ICartService
{
    /// <summary>The owner's Cart with current prices and stock. An owner with no Cart yet gets <see cref="CartView.Empty"/>.</summary>
    Task<CartView> GetCartAsync(CartOwner owner);

    /// <summary>Adds <paramref name="quantity"/> (default one) of a Product, capped at stock. A Guest owner must carry a token.</summary>
    Task<CartChange> AddAsync(CartOwner owner, int productId, int quantity = 1);

    /// <summary>Sets an existing line's quantity, capped at stock; zero or less removes the line. A Product not in the Cart is left alone.</summary>
    Task<CartChange> SetQuantityAsync(CartOwner owner, int productId, int quantity);

    Task RemoveAsync(CartOwner owner, int productId);

    /// <summary>Deletes the owner's Cart and all its lines (after a successful Checkout). An owner with no Cart is left alone.</summary>
    Task ClearAsync(CartOwner owner);

    /// <summary>Whether a Guest Cart (live or expired) exists for this token: how a client-supplied token is told apart from one the server issued.</summary>
    Task<bool> GuestCartExistsAsync(string guestToken);

    /// <summary>Moves the Guest Cart into the Customer's Cart (quantities add, capped at stock) and deletes the Guest Cart.</summary>
    Task MergeGuestCartAsync(string guestToken, int customerId);
}

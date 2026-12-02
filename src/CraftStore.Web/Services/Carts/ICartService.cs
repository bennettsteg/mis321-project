namespace CraftStore.Web.Services.Carts;

/// <summary>
/// Cart storage, behind an interface so it can change. Quantities never exceed stock; views read price and stock
/// fresh.
/// </summary>
public interface ICartService
{
    /// <summary>The owner's Cart with current prices and stock, or <see cref="CartView.Empty"/>.</summary>
    Task<CartView> GetCartAsync(CartOwner owner);

    /// <summary>
    /// Adds <paramref name="quantity"/> (default 1), capped at stock. A Guest owner needs a token.
    /// </summary>
    Task<CartChange> AddAsync(CartOwner owner, int productId, int quantity = 1);

    /// <summary>
    /// Sets a line's quantity, capped at stock; zero or less removes it. Products not in the Cart are ignored.
    /// </summary>
    Task<CartChange> SetQuantityAsync(CartOwner owner, int productId, int quantity);

    Task RemoveAsync(CartOwner owner, int productId);

    /// <summary>Deletes the owner's Cart and lines (after successful Checkout), if any.</summary>
    Task ClearAsync(CartOwner owner);

    /// <summary>Whether a Guest Cart (live or expired) exists for this token, i.e. the server issued it.</summary>
    Task<bool> GuestCartExistsAsync(string guestToken);

    /// <summary>
    /// Merges the Guest Cart into the Customer's (quantities add, capped at stock) and deletes it.
    /// </summary>
    Task MergeGuestCartAsync(string guestToken, int customerId);
}

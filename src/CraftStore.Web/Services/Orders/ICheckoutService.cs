using CraftStore.Web.Services.Carts;

namespace CraftStore.Web.Services.Orders;

public interface ICheckoutService
{
    /// <summary>
    /// Turns the owner's Cart into an Online Order, decrements stock and empties the Cart, all in one save. Nothing is
    /// created or changed unless every line is in stock. No payment is processed.
    /// </summary>
    Task<CheckoutResult> CheckoutAsync(CartOwner owner, CheckoutContact? guestContact);
}

/// <summary>Contact details a Guest supplies at Checkout. A Customer's come from their account.</summary>
public record CheckoutContact(string Name, string Email);

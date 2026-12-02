using CraftStore.Web.Services.Carts;

namespace CraftStore.Web.Services.Orders;

/// <summary>Turns a Cart into an Online Order. See GLOSSARY.md (Checkout, Order).</summary>
public interface ICheckoutService
{
    /// <summary>
    /// Validates the form, re-checks stock and prices, then saves the Order, reduces stock and clears the Cart, all
    /// or nothing.
    /// </summary>
    /// <param name="expectedTotal">The total shown to the shopper; if prices changed since, nothing is
    /// placed.</param>
    Task<CheckoutResult> PlaceOrderAsync(CartOwner owner, CheckoutForm form, decimal? expectedTotal = null);
}

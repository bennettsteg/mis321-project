using System.ComponentModel.DataAnnotations;
using CraftStore.Web.Services.Carts;
using CraftStore.Web.Services.Orders;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace CraftStore.Web.Pages;

/// <summary>
/// Demo Checkout: a Customer's name and email come from their account, a Guest supplies them here. No payment is
/// processed. Success redirects to the confirmation page so a refresh never places the Order twice.
/// </summary>
public class CheckoutModel(ICartService cartService, ICheckoutService checkoutService) : PageModel
{
    public const string ConfirmationCodeKey = "OrderConfirmationCode";

    [BindProperty] public InputModel Input { get; set; } = new();

    public CartView Cart { get; private set; } = CartView.Empty;

    public bool IsGuest { get; private set; }

    public async Task<IActionResult> OnGetAsync() => await LoadAsync() ?? Page();

    public async Task<IActionResult> OnPostAsync()
    {
        var owner = CartCookie.OwnerOf(HttpContext);
        IsGuest = owner.CustomerId is null;

        // A signed-in Customer's contact details come from their account, so there is nothing to validate.
        if (!IsGuest)
            ModelState.Clear();

        if (!ModelState.IsValid)
        {
            Cart = await cartService.GetCartAsync(owner);
            return Cart.Lines.Count == 0 ? RedirectToPage("/Cart") : Page();
        }

        var contact = IsGuest ? new CheckoutContact(Input.Name.Trim(), Input.Email.Trim()) : null;
        var result = await checkoutService.CheckoutAsync(owner, contact);

        if (result.Success)
        {
            TempData[ConfirmationCodeKey] = result.ConfirmationCode;
            return RedirectToPage("/OrderConfirmation");
        }

        if (result.Failure == CheckoutFailure.EmptyCart)
            return RedirectToPage("/Cart");

        Cart = await cartService.GetCartAsync(owner);
        ModelState.AddModelError(string.Empty, result.Failure == CheckoutFailure.InsufficientStock
            ? $"Not enough stock for: {string.Join(", ", result.ShortProducts)}. Update your cart and try again."
            : "We could not use your contact details. Please try again.");
        return Page();
    }

    private async Task<IActionResult?> LoadAsync()
    {
        var owner = CartCookie.OwnerOf(HttpContext);
        IsGuest = owner.CustomerId is null;
        Cart = await cartService.GetCartAsync(owner);
        return Cart.Lines.Count == 0 ? RedirectToPage("/Cart") : null;
    }

    public class InputModel
    {
        [Required(ErrorMessage = "Enter your name.")]
        public string Name { get; set; } = "";

        [Required(ErrorMessage = "Enter your email.")]
        [EmailAddress(ErrorMessage = "Enter a valid email address.")]
        public string Email { get; set; } = "";
    }
}

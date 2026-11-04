using System.Security.Claims;
using CraftStore.Web.Services.Carts;
using CraftStore.Web.Services.Orders;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace CraftStore.Web.Pages.Checkout;

/// <summary>
/// The Checkout page (/Checkout): contact email, shipping address and the simulated card, beside an order summary.
/// Open to Guests and Customers alike. The form is a plain POST (antiforgery-validated by Razor Pages); all the
/// real work and every re-check happens in <see cref="ICheckoutService"/>.
/// </summary>
public class IndexModel(ICartService cartService, ICheckoutService checkoutService) : PageModel
{
    [BindProperty] public CheckoutForm Input { get; set; } = new();

    /// <summary>The total the shopper was shown, posted back so a price change in between is caught.</summary>
    [BindProperty] public decimal? ExpectedTotal { get; set; }

    public CartView Cart { get; private set; } = CartView.Empty;

    /// <summary>A message shown at the top of the form (e.g. prices changed), when the page is shown again.</summary>
    public string? Notice { get; private set; }

    public async Task<IActionResult> OnGetAsync()
    {
        Cart = await cartService.GetCartAsync(CartCookie.OwnerOf(HttpContext));
        if (SendBackToCart() is { } redirect)
            return redirect;

        // A logged-in Customer's email is filled in for them (they can still change it for this Order).
        if (User.Identity?.IsAuthenticated == true)
            Input.Email = User.FindFirstValue(ClaimTypes.Email) ?? "";

        return Page();
    }

    public async Task<IActionResult> OnPostAsync()
    {
        var owner = CartCookie.OwnerOf(HttpContext);

        // Field rules failed: show the form again with messages, without touching the Cart or the database.
        if (!ModelState.IsValid)
            return await ShowAgainAsync(owner);

        var result = await checkoutService.PlaceOrderAsync(owner, Input, ExpectedTotal);
        switch (result.Outcome)
        {
            case CheckoutOutcome.Placed:
                // The Guest's Cart is gone, so retire its cookie too; the next add starts a fresh one.
                if (owner.CustomerId is null)
                    CartCookie.Clear(HttpContext);
                return RedirectToPage("/Checkout/Confirmation", new { code = result.ConfirmationCode });

            case CheckoutOutcome.Invalid:
                foreach (var (field, message) in result.Errors!)
                    ModelState.AddModelError($"{nameof(Input)}.{field}", message);
                return await ShowAgainAsync(owner);

            case CheckoutOutcome.TotalChanged:
                Notice = "Prices changed since you started Checkout. Check the new total, then place your order again.";
                return await ShowAgainAsync(owner);

            case CheckoutOutcome.CartNeedsReview:
                TempData[CartModel.NoticeKey] = "Some items in your cart changed in stock. Review your cart, then check out again.";
                return RedirectToPage("/Cart");

            default: // EmptyCart
                return RedirectToPage("/Cart");
        }
    }

    /// <summary>Re-displays the form with fresh totals. The card number and security code are never echoed back into the page.</summary>
    private async Task<IActionResult> ShowAgainAsync(CartOwner owner)
    {
        Cart = await cartService.GetCartAsync(owner);
        if (SendBackToCart() is { } redirect)
            return redirect;

        Input.CardNumber = "";
        Input.CardCvc = "";
        return Page();
    }

    /// <summary>Checkout only opens for a Cart that can be bought exactly as it is; otherwise the Cart page explains why.</summary>
    private IActionResult? SendBackToCart()
    {
        if (Cart.Lines.Count == 0)
            return RedirectToPage("/Cart");

        if (!Cart.CanCheckout)
        {
            TempData[CartModel.NoticeKey] = "Some items in your cart changed in stock. Review your cart, then check out again.";
            return RedirectToPage("/Cart");
        }

        return null;
    }
}

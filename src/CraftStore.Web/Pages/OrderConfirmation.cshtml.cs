using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace CraftStore.Web.Pages;

/// <summary>
/// Shows the Order Confirmation Code once after Checkout. The code is carried in TempData rather than the URL and the
/// page never looks an Order up, so it cannot be used to read someone else's Order.
/// </summary>
public class OrderConfirmationModel : PageModel
{
    public string Code { get; private set; } = "";

    public IActionResult OnGet()
    {
        // Peek so a refresh of the confirmation page still shows the code.
        if (TempData.Peek(CheckoutModel.ConfirmationCodeKey) is not string code)
            return RedirectToPage("/Index");

        Code = code;
        return Page();
    }
}

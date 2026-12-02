using CraftStore.Web.Services.Orders;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace CraftStore.Web.Pages.Checkout;

/// <summary>
/// Where Checkout lands (/Checkout/Confirmation/{code}). The code is the only key, so only enough to recognise the
/// Order is shown (<see cref="OrderConfirmationView"/>).
/// </summary>
public class ConfirmationModel(IOrderLookupService orders) : PageModel
{
    public OrderConfirmationView? Order { get; private set; }

    public async Task OnGetAsync(string code)
    {
        // The page names a person, so browsers and proxies must not keep a copy of it.
        Response.Headers.CacheControl = "no-store";

        Order = await orders.FindByConfirmationCodeAsync(code);
        if (Order is null)
            Response.StatusCode = StatusCodes.Status404NotFound;   // still render the friendly "not found" message
    }
}

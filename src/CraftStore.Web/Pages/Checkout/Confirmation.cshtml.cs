using CraftStore.Web.Services.Orders;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace CraftStore.Web.Pages.Checkout;

/// <summary>
/// The Order confirmation page (/Checkout/Confirmation/{code}), where Checkout lands after placing an Order.
/// The code in the URL is the only key, so the page shows just enough to recognise the Order (see <see cref="OrderConfirmationView"/>).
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

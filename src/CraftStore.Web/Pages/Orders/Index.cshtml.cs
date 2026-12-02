using System.Security.Claims;
using CraftStore.Web.Models;
using CraftStore.Web.Services.Orders;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace CraftStore.Web.Pages.Orders;

/// <summary>
/// /Orders: a Customer sees their Orders and returns. A Guest can log in or look up one Order by its Order
/// Confirmation Code (the only key for a Guest Order).
/// </summary>
public class IndexModel(IOrderLookupService orders) : PageModel
{
    /// <summary>The Order Confirmation Code a Guest typed into the lookup form.</summary>
    [BindProperty(SupportsGet = true)] public string? Code { get; set; }

    public bool IsSignedIn { get; private set; }
    public IReadOnlyList<OrderSummary> Orders { get; private set; } = [];
    public IReadOnlyList<OrderSummary> Returns { get; private set; } = [];

    /// <summary>The Order a Guest looked up, or null when none was asked for or none matched.</summary>
    public OrderSummary? LookedUp { get; private set; }
    public bool LookupMissed { get; private set; }

    public async Task OnGetAsync()
    {
        // Lists a person's purchases, so browsers and proxies must not keep a copy.
        Response.Headers.CacheControl = "no-store";

        if (User.Identity?.IsAuthenticated == true && int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var customerId))
        {
            IsSignedIn = true;
            Orders = await orders.GetOrdersForCustomerAsync(customerId);
            Returns = Orders.Where(o => o.Status == OrderStatus.Returned).ToList();
            return;
        }

        if (!string.IsNullOrWhiteSpace(Code))
        {
            LookedUp = await orders.FindSummaryByConfirmationCodeAsync(Code);
            LookupMissed = LookedUp is null;
        }
    }
}

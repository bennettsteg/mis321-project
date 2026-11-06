namespace CraftStore.Web.Models;

/// <summary>
/// Where an Order is in its life. Checkout creates Placed Orders; Returned marks one whose items came back, and is
/// what the Orders &amp; Returns page lists under "Returns". Nothing sets Returned yet: processing a return is a
/// Staff / POS action, which is deferred (see CLAUDE.md).
/// </summary>
public enum OrderStatus
{
    Placed,
    Returned
}

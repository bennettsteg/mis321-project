namespace CraftStore.Web.Models;

/// <summary>
/// Order lifecycle. Checkout creates Placed; Returned means items came back (listed under "Returns" on Orders &amp;
/// Returns). Nothing sets Returned yet: processing returns is a deferred Staff / POS action (see CLAUDE.md).
/// </summary>
public enum OrderStatus
{
    Placed,
    Returned
}

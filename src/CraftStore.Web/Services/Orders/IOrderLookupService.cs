namespace CraftStore.Web.Services.Orders;

/// <summary>Read-only access to Orders by Order Confirmation Code (a Guest's only key).</summary>
public interface IOrderLookupService
{
    /// <summary>
    /// The Order for this code, or null. Ignores case and surrounding spaces ("cs-7k3p9qxm " works).
    /// </summary>
    Task<OrderConfirmationView?> FindByConfirmationCodeAsync(string? code);

    /// <summary>
    /// Like <see cref="FindByConfirmationCodeAsync"/>, but a summary with Status; how a Guest checks an Order.
    /// </summary>
    Task<OrderSummary?> FindSummaryByConfirmationCodeAsync(string? code);

    /// <summary>This Customer's Orders, newest first. Never Guest Orders (they have no Customer).</summary>
    Task<IReadOnlyList<OrderSummary>> GetOrdersForCustomerAsync(int customerId);
}

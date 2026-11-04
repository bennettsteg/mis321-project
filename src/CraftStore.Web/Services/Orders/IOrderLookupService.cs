namespace CraftStore.Web.Services.Orders;

/// <summary>Read-only access to placed Orders by their Order Confirmation Code (the sole lookup key for a Guest).</summary>
public interface IOrderLookupService
{
    /// <summary>The Order for this code, or null. Case and surrounding spaces are ignored, so "cs-7k3p9qxm " works.</summary>
    Task<OrderConfirmationView?> FindByConfirmationCodeAsync(string? code);
}

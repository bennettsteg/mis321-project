namespace CraftStore.Web.Models;

/// <summary>Where an Order stands. New Orders are <see cref="Placed"/>.</summary>
public enum OrderStatus
{
    Placed,
    Ready,
    Completed,
    Cancelled
}

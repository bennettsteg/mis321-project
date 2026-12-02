namespace CraftStore.Web.Services.Carts;

/// <summary>A Cart owner: a Customer, or a Guest by token. Neither means a Guest with no Cart yet.</summary>
public readonly record struct CartOwner(int? CustomerId, string? GuestToken)
{
    public static CartOwner Customer(int customerId) => new(customerId, null);
    public static CartOwner Guest(string? token) => new(null, token);
}

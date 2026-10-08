namespace CraftStore.Web.Services.Carts;

/// <summary>Who a Cart belongs to: a Customer, or a Guest identified by the cart token. Neither set means a Guest with no Cart yet.</summary>
public readonly record struct CartOwner(int? CustomerId, string? GuestToken)
{
    public static CartOwner Customer(int customerId) => new(customerId, null);
    public static CartOwner Guest(string? token) => new(null, token);
}

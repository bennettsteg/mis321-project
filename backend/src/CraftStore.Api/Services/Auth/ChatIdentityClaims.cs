namespace CraftStore.Api.Services.Auth;

/// <summary>Custom JWT claim types used to resolve a caller's chat identity tier server-side.</summary>
public static class ChatIdentityClaims
{
    public const string Tier = "craftstore:tier";
    public const string Role = "craftstore:role";

    public const string TierCustomer = "Customer";
    public const string TierStaff = "Staff";
}

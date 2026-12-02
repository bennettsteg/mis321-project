namespace CraftStore.Web.Services.Auth;

/// <summary>
/// Claim type on Customer and Staff principals for resolving chat identity tier server-side. Staff Role is the
/// standard role claim.
/// </summary>
public static class ChatIdentityClaims
{
    public const string Tier = "craftstore:tier";

    public const string TierCustomer = "Customer";
    public const string TierStaff = "Staff";
}

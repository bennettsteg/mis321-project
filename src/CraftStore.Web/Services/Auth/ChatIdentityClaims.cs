namespace CraftStore.Web.Services.Auth;

/// <summary>The custom claim type (set on the Customer and Staff cookie principals) used to resolve a caller's chat identity tier server-side. A Staff member's Role is the standard role claim.</summary>
public static class ChatIdentityClaims
{
    public const string Tier = "craftstore:tier";

    public const string TierCustomer = "Customer";
    public const string TierStaff = "Staff";
}

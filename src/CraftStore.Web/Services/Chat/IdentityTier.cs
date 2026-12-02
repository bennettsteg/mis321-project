namespace CraftStore.Web.Services.Chat;

/// <summary>
/// The tier chat tool authorization keys on, resolved server-side from a verified auth cookie or token, never client
/// input.
/// </summary>
public enum IdentityTier
{
    Guest,
    Customer,
    Cashier,
    Manager
}

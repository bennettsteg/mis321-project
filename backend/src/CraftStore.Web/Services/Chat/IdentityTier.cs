namespace CraftStore.Web.Services.Chat;

/// <summary>The identity tier the AI Chat Assistant's tool authorization is keyed on. Resolved server-side from a verified JWT — never from client input.</summary>
public enum IdentityTier
{
    Guest,
    Customer,
    Manager
}

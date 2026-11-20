namespace CraftStore.Web.Services.Chat.Tools.Sql;

/// <summary>
/// Well-known names for <see cref="SqlParameterBindingMode.SystemReserved"/> parameters that
/// <see cref="CraftStore.Web.Services.Chat.ChatOrchestrationService"/> knows how to substitute server-side from
/// the caller's resolved identity, rather than from anything the model supplies (the validator already refuses
/// any model-supplied value for these - see <see cref="SqlToolCallValidator"/>). A tool declares a
/// <see cref="SqlParameterBindingMode.SystemReserved"/> parameter using one of these names in its
/// <see cref="SqlToolContract"/>; the orchestration layer matches on the name to decide which identity-derived
/// value to bind. Extend this list - and <c>ChatOrchestrationService.ResolveSystemReservedValue</c> - when a
/// future tool needs a different identity-derived value; don't invent an ad hoc parameter name for a concept
/// that already has one here.
/// </summary>
public static class ChatSystemReservedParameterNames
{
    /// <summary>
    /// The authenticated Customer's own id (<see cref="CraftStore.Web.Models.Customer.Id"/>), bound from the
    /// Customer cookie's NameIdentifier claim - resolved in <see cref="CraftStore.Web.Controllers.ChatController"/>,
    /// never from anything the model writes. Used by Customer-scoped tools (e.g. the Orders tool, issue #40).
    /// </summary>
    public const string CustomerId = "customerId";
}

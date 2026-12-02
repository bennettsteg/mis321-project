namespace CraftStore.Web.Services.Chat.Tools.Sql;

/// <summary>
/// Names of <see cref="SqlParameterBindingMode.SystemReserved"/> parameters that
/// <see cref="CraftStore.Web.Services.Chat.ChatOrchestrationService"/> fills from the caller's identity
/// (model-supplied values are refused by <see cref="SqlToolCallValidator"/>). Tools declare them in their
/// <see cref="SqlToolContract"/>. For a new identity-derived value, extend this list and
/// <c>ChatOrchestrationService.ResolveSystemReservedValue</c> rather than inventing ad hoc names.
/// </summary>
public static class ChatSystemReservedParameterNames
{
    /// <summary>
    /// The Customer's id (<see cref="CraftStore.Web.Models.Customer.Id"/>) from the cookie's NameIdentifier claim
    /// (<see cref="CraftStore.Web.Controllers.ChatController"/>), never from the model. Used by Customer-scoped
    /// tools (issue #40).
    /// </summary>
    public const string CustomerId = "customerId";
}

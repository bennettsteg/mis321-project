namespace CraftStore.Web.Contracts.Chat;

/// <summary>A prior conversation turn, client-supplied since chat history isn't persisted.</summary>
public record ChatTurnDto(string Role, string Content);

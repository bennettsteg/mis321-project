namespace CraftStore.Api.Contracts.Chat;

/// <summary>A prior turn in the conversation, client-supplied since chat history isn't persisted server-side.</summary>
public record ChatTurnDto(string Role, string Content);

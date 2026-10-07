namespace CraftStore.Web.Contracts.Chat;

public record ChatRequestDto(string Message, IReadOnlyList<ChatTurnDto>? History);

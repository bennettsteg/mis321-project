namespace CraftStore.Api.Contracts.Chat;

public record ChatRequestDto(string Message, IReadOnlyList<ChatTurnDto>? History);

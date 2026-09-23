namespace CraftStore.Api.Services.Chat;

/// <summary>A tool invocation requested by the model. ArgumentsJson is the raw JSON object of arguments.</summary>
public record ChatToolCall(string Name, string ArgumentsJson);

using CraftStore.Web.Services.Chat.Tools;
namespace CraftStore.Web.Services.Chat.Providers;

/// <summary>
/// Sends a chat turn and tool definitions to the model. An interface (ADR 0003) so the tool loop is testable without
/// Ollama and swappable to a hosted API-key model.
/// </summary>
public interface IChatModelClient
{
    Task<ChatModelResult> SendAsync(IReadOnlyList<ChatMessage> messages, IReadOnlyList<ChatToolDefinition> tools, CancellationToken cancellationToken = default);
}

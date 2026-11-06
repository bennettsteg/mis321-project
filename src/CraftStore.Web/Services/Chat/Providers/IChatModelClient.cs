using CraftStore.Web.Services.Chat.Tools;
namespace CraftStore.Web.Services.Chat.Providers;

/// <summary>Sends a chat turn plus tool definitions to the underlying model. Kept behind an interface per ADR 0003 so the tool-calling loop is testable without a live Ollama instance and swappable to a hosted API-key model later.</summary>
public interface IChatModelClient
{
    Task<ChatModelResult> SendAsync(IReadOnlyList<ChatMessage> messages, IReadOnlyList<ChatToolDefinition> tools, CancellationToken cancellationToken = default);
}

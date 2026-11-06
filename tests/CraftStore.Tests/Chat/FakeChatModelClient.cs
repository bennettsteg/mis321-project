using CraftStore.Web.Services.Chat;
using CraftStore.Web.Services.Chat.Providers;
using CraftStore.Web.Services.Chat.Tools;

namespace CraftStore.Tests;

/// <summary>Scripted IChatModelClient stand-in for a live Ollama instance, per issue #1's testing decisions.</summary>
public class FakeChatModelClient(params ChatModelResult[] responses) : IChatModelClient
{
    private readonly Queue<ChatModelResult> _scriptedResponses = new(responses);

    public List<IReadOnlyList<ChatMessage>> MessagesPerCall { get; } = [];
    public List<IReadOnlyList<ChatToolDefinition>> ToolsPerCall { get; } = [];
    public int CallCount { get; private set; }

    public Task<ChatModelResult> SendAsync(IReadOnlyList<ChatMessage> messages, IReadOnlyList<ChatToolDefinition> tools, CancellationToken cancellationToken = default)
    {
        CallCount++;
        MessagesPerCall.Add(messages);
        ToolsPerCall.Add(tools);

        var response = _scriptedResponses.Count > 0
            ? _scriptedResponses.Dequeue()
            : ChatModelResult.FromText("(no more scripted responses)");

        return Task.FromResult(response);
    }
}

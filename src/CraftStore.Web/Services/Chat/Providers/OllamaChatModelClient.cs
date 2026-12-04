using System.Text.Json;
using System.Text.Json.Serialization;
using CraftStore.Web.Services.Chat.Tools;

namespace CraftStore.Web.Services.Chat.Providers;

/// <summary>
/// Calls local Ollama's /api/chat (ADR 0003). The backend proxies browser requests, so clients never reach Ollama.
/// </summary>
public class OllamaChatModelClient(HttpClient httpClient, IConfiguration configuration) : IChatModelClient
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public async Task<ChatModelResult> SendAsync(IReadOnlyList<ChatMessage> messages, IReadOnlyList<ChatToolDefinition> tools, CancellationToken cancellationToken = default)
    {
        var model = configuration["Ollama:Model"] ?? "qwen3:8b";

        var request = new OllamaRequest(
            model,
            messages.Select(ToWireMessage).ToList(),
            tools.Count > 0 ? tools.Select(ToWireTool).ToList() : null,
            Stream: false,
            Think: false);

        using var response = await httpClient.PostAsJsonAsync("/api/chat", request, JsonOptions, cancellationToken);
        response.EnsureSuccessStatusCode();

        var payload = await response.Content.ReadFromJsonAsync<OllamaResponse>(JsonOptions, cancellationToken)
            ?? throw new InvalidOperationException("Ollama returned an empty response.");

        var toolCalls = payload.Message.ToolCalls;
        if (toolCalls is { Count: > 0 })
        {
            var parsed = toolCalls
                .Select(tc => new ChatToolCall(tc.Function.Name, tc.Function.Arguments.GetRawText()))
                .ToList();
            return ChatModelResult.FromToolCalls(parsed);
        }

        return ChatModelResult.FromText(payload.Message.Content ?? string.Empty);
    }

    private static OllamaMessage ToWireMessage(ChatMessage message)
    {
        var role = message.Role switch
        {
            ChatRole.System => "system",
            ChatRole.User => "user",
            ChatRole.Assistant => "assistant",
            ChatRole.Tool => "tool",
            _ => throw new ArgumentOutOfRangeException(nameof(message))
        };

        List<OllamaToolCall>? wireToolCalls = message.ToolCalls is { Count: > 0 }
            ? message.ToolCalls
                .Select(tc => new OllamaToolCall(new OllamaFunctionCall(tc.Name, JsonDocument.Parse(tc.ArgumentsJson).RootElement)))
                .ToList()
            : null;

        return new OllamaMessage(role, message.Content, wireToolCalls);
    }

    private static OllamaTool ToWireTool(ChatToolDefinition tool) =>
        new("function", new OllamaFunctionDef(tool.Name, tool.Description, tool.ParametersSchema));

    /// <summary>
    /// Think: false turns off hybrid-reasoning models' (e.g. qwen3) chain-of-thought. Routing a chat message to a
    /// tool doesn't need deep reasoning, and thinking adds real latency to every turn (measured ~15x on qwen3:8b
    /// for a trivial reply) for no accuracy benefit here. Models without hybrid reasoning (e.g. qwen2.5) ignore it.
    /// </summary>
    private record OllamaRequest(string Model, List<OllamaMessage> Messages, List<OllamaTool>? Tools, bool Stream, bool Think);

    private record OllamaMessage(string Role, string Content, [property: JsonPropertyName("tool_calls")] List<OllamaToolCall>? ToolCalls = null);

    private record OllamaToolCall([property: JsonPropertyName("function")] OllamaFunctionCall Function);

    private record OllamaFunctionCall(string Name, JsonElement Arguments);

    private record OllamaTool(string Type, OllamaFunctionDef Function);

    private record OllamaFunctionDef(string Name, string Description, object Parameters);

    private record OllamaResponse(OllamaMessage Message, bool Done);
}

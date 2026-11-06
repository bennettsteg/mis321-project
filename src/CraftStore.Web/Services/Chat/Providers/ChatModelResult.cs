namespace CraftStore.Web.Services.Chat.Providers;

public record ChatModelResult(string? Text, IReadOnlyList<ChatToolCall> ToolCalls)
{
    public bool HasToolCalls => ToolCalls.Count > 0;
    public static ChatModelResult FromText(string text) => new(text, []);
    public static ChatModelResult FromToolCalls(IReadOnlyList<ChatToolCall> calls) => new(null, calls);
}

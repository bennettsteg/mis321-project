namespace CraftStore.Web.Services.Chat.Providers;

public enum ChatRole
{
    System,
    User,
    Assistant,
    Tool
}

public record ChatMessage(ChatRole Role, string Content, IReadOnlyList<ChatToolCall>? ToolCalls = null)
{
    public static ChatMessage System(string content) => new(ChatRole.System, content);
    public static ChatMessage User(string content) => new(ChatRole.User, content);
    public static ChatMessage Assistant(string content, IReadOnlyList<ChatToolCall>? toolCalls = null) => new(ChatRole.Assistant, content, toolCalls);
    public static ChatMessage ToolResult(string content) => new(ChatRole.Tool, content);
}

using System.Text.Json;

namespace CraftStore.Web.Services.Chat.Tools;

public record ChatToolResult(bool Success, string Content)
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public static ChatToolResult Ok(object payload) => new(true, JsonSerializer.Serialize(payload, JsonOptions));
    public static ChatToolResult NotFound(string message) => new(false, message);
}

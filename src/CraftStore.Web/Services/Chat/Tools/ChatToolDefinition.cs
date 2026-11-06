using CraftStore.Web.Services.Chat.Providers;
namespace CraftStore.Web.Services.Chat.Tools;

/// <summary>A tool definition in the provider-agnostic shape (JSON-schema parameters object) that both the Ollama and any future hosted-model client can serialize per ADR 0003.</summary>
public record ChatToolDefinition(string Name, string Description, object ParametersSchema)
{
    public static ChatToolDefinition SingleStringParam(string name, string description, string paramName, string paramDescription) =>
        new(name, description, new
        {
            type = "object",
            properties = new Dictionary<string, object>
            {
                [paramName] = new { type = "string", description = paramDescription }
            },
            required = new[] { paramName }
        });
}

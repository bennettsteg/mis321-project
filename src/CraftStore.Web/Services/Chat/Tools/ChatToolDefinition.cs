using CraftStore.Web.Services.Chat.Providers;
namespace CraftStore.Web.Services.Chat.Tools;

/// <summary>
/// Provider-agnostic tool definition (JSON-schema parameters) that Ollama or a future hosted client can serialize
/// (ADR 0003).
/// </summary>
public record ChatToolDefinition(string Name, string Description, object ParametersSchema);

namespace CraftStore.Web.Services.Chat.Tools.Sql;

/// <summary>
/// Model arguments for a SQL-authoring tool: a parameterized query template (no inline literals) and placeholder
/// values. Replaces the single-string
/// <see cref="CraftStore.Web.Services.Chat.Providers.ChatToolCall.ArgumentsJson"/> contract for these tools.
/// </summary>
public sealed record SqlToolCallArguments(string QueryTemplate, IReadOnlyDictionary<string, object?> Parameters);

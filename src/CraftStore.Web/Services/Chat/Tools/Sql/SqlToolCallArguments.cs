namespace CraftStore.Web.Services.Chat.Tools.Sql;

/// <summary>
/// The structured arguments a model submits for a SQL-authoring tool call: a parameterized query template
/// (placeholders only — no inline literals) plus a flat map of placeholder name to model-supplied value.
/// This is the new tool-call argument shape; it replaces the old single-string-argument contract
/// (<see cref="CraftStore.Web.Services.Chat.Providers.ChatToolCall.ArgumentsJson"/>) for SQL-authoring tools.
/// </summary>
public sealed record SqlToolCallArguments(string QueryTemplate, IReadOnlyDictionary<string, object?> Parameters);

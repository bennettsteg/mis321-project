namespace CraftStore.Web.Services.Chat.Tools.Sql;

/// <summary>The rows a <see cref="SqlToolQueryExecutor"/> run returned, and whether the server-side row cap truncated them.</summary>
public sealed record SqlToolQueryResult(IReadOnlyList<Dictionary<string, object?>> Rows, bool Truncated);

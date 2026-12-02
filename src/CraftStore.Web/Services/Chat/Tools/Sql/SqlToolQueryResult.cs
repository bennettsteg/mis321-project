namespace CraftStore.Web.Services.Chat.Tools.Sql;

/// <summary>Rows returned, and whether the server-side row cap truncated them.</summary>
public sealed record SqlToolQueryResult(IReadOnlyList<Dictionary<string, object?>> Rows, bool Truncated);

using CraftStore.Web.Services.Chat.Tools.Sql;

namespace CraftStore.Web.Services.Chat.Tools;

/// <summary>
/// A self-registering SQL-authoring chat tool (issue #37). Via <see cref="Contract"/> it declares a curated schema
/// (allowlisted tables/columns, never a raw dump), parameters, allowed tiers and statement types (reusing the #36
/// validator types). Add a tool by implementing this and adding it to the endpoint's set in
/// <see cref="ChatToolSets"/>, not by flat DI registration (each endpoint needs its own instances and read-only
/// <c>DbContext</c>, issue #43).
/// </summary>
public interface IChatTool
{
    /// <summary>Name the model calls, e.g. "queryPolicy". Must be unique.</summary>
    string Name { get; }

    /// <summary>
    /// Tiers allowed to call this tool, enforced by orchestration (never the tool) before validation or execution.
    /// </summary>
    IReadOnlyList<IdentityTier> AllowedTiers { get; }

    /// <summary>
    /// Allowed tables/columns, placeholder parameters and statement types (SELECT and WITH by default,
    /// <see cref="SqlToolContract.DefaultAllowedStatementTypes"/>). <see cref="SqlToolCallValidator"/> checks every
    /// call against it before execution.
    /// </summary>
    SqlToolContract Contract { get; }

    /// <summary>
    /// What the model sees: name, description and SQL-authoring instructions (curated schema, placeholder
    /// names/types), never the real schema.
    /// </summary>
    ChatToolDefinition GetDefinition();

    /// <summary>
    /// Runs a query already accepted by <see cref="SqlToolCallValidator"/> for this <see cref="Contract"/>, with
    /// ADO.NET parameter binding (never concatenation) on this tool's <c>DbContext</c>. Use
    /// <see cref="SqlToolQueryExecutor"/> so the row cap and timeout apply uniformly. Orchestration handles retry
    /// and logging; this just runs and shapes the result.
    /// </summary>
    Task<ChatToolResult> ExecuteAsync(string query, IReadOnlyDictionary<string, object?> boundParameters, CancellationToken cancellationToken = default);
}

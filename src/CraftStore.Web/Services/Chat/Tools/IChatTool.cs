using CraftStore.Web.Services.Chat.Tools.Sql;

namespace CraftStore.Web.Services.Chat.Tools;

/// <summary>
/// A self-registering, SQL-authoring chat tool (issue #37). Each implementation declares a curated schema (an
/// allowlist of only the tables/columns relevant to its purpose - never a raw schema dump), a parameter
/// contract, the identity tiers permitted to call it, and the SQL statement types it allows the model to author
/// (all via <see cref="Contract"/>, reusing the #36 validator's types). New tools are added by implementing this
/// interface and registering themselves with DI, e.g.:
/// <code>services.AddScoped&lt;IChatTool, PolicyTool&gt;();</code>
/// rather than by editing a shared dictionary file. <see cref="ChatOrchestrationService"/> discovers every
/// registered <see cref="IChatTool"/> via a constructor-injected <c>IEnumerable&lt;IChatTool&gt;</c>.
/// </summary>
public interface IChatTool
{
    /// <summary>The tool-call name the model uses to invoke this tool, e.g. "queryPolicy". Must be unique across all registered tools.</summary>
    string Name { get; }

    /// <summary>The identity tiers permitted to invoke this tool. Enforced by the orchestration layer before validation or execution - never by the tool itself.</summary>
    IReadOnlyList<IdentityTier> AllowedTiers { get; }

    /// <summary>
    /// This tool's curated schema and parameter contract: the only tables/columns the tool's queries may touch,
    /// the parameters the model may reference as placeholders, and the SQL statement types it permits (SELECT
    /// and WITH by default - see <see cref="SqlToolContract.DefaultAllowedStatementTypes"/>). Every call against
    /// this tool is validated against this contract by <see cref="SqlToolCallValidator"/> before execution.
    /// </summary>
    SqlToolContract Contract { get; }

    /// <summary>
    /// The tool-call-able definition shown to the model: this tool's name, a natural-language description of
    /// what it answers, and the SQL-authoring instructions - the curated schema and the placeholder names/types
    /// the model may reference in a query template. Never includes a raw dump of the real database schema.
    /// </summary>
    ChatToolDefinition GetDefinition();

    /// <summary>
    /// Executes a query that has already been accepted by <see cref="SqlToolCallValidator"/> against this tool's
    /// own <see cref="Contract"/>, using ADO.NET parameter binding (never string concatenation) against this
    /// tool's backing <c>DbContext</c> - for now, the single existing <c>CraftStoreDbContext</c> (issue #42/#43
    /// will wire this to per-context read-only connections instead). Implementations should execute via
    /// <see cref="SqlToolQueryExecutor"/> so the row cap and statement timeout apply uniformly across every tool
    /// instead of being re-implemented per tool. The orchestration layer applies the retry-then-fail-closed
    /// behavior and logging around this call; this method only needs to run the query and shape the result.
    /// </summary>
    Task<ChatToolResult> ExecuteAsync(string query, IReadOnlyDictionary<string, object?> boundParameters, CancellationToken cancellationToken = default);
}

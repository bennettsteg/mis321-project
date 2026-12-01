using CraftStore.Web.Data;
using CraftStore.Web.Services.Chat.Tools.Sql;

namespace CraftStore.Web.Services.Chat.Tools;

/// <summary>
/// Answers return/exchange policy questions by letting the model author read-only SQL against a curated
/// PolicyDocuments(Key, Title, Content) schema (see <see cref="CraftStore.Web.Models.PolicyDocument"/>). Proves
/// the self-registering <see cref="IChatTool"/> framework end-to-end (issue #37) and replaces the old
/// single-string-argument getReturnPolicy tool. Allowed for every identity tier, same as the tool it replaces.
/// </summary>
public class PolicyTool(CraftStoreDbContext context) : IChatTool
{
    public string Name => "queryPolicy";

    public IReadOnlyList<IdentityTier> AllowedTiers { get; } =
        [IdentityTier.Guest, IdentityTier.Customer, IdentityTier.Cashier, IdentityTier.Manager];

    public SqlToolContract Contract { get; } = new(
    [
        new SqlToolParameter("key", SqlParameterType.String, SqlParameterBindingMode.ExactMatch),
        new SqlToolParameter("topic", SqlParameterType.String, SqlParameterBindingMode.ContainsSearch)
    ]);

    public ChatToolDefinition GetDefinition() => new(
        Name,
        "Look up the store's return or exchange policy. Author a single read-only SQL query against the " +
        "curated schema below; do not guess the policy text.",
        new
        {
            type = "object",
            properties = new Dictionary<string, object>
            {
                ["queryTemplate"] = new
                {
                    type = "string",
                    description =
                        "A single parameterized SELECT or WITH statement against this curated schema: " +
                        "PolicyDocuments(`Key`, Title, Content) - one row per policy topic (e.g. \"returns\", " +
                        "\"exchanges\"). `Key` is a reserved word in SQL and must always be written with " +
                        "backticks exactly as shown, never bare. There is no column named Topic - search the " +
                        "Title column instead. Reference parameters as @key / @topic placeholders; never " +
                        "inline a literal value. Examples: SELECT Title, Content FROM PolicyDocuments WHERE " +
                        "`Key` = @key -- or -- SELECT Title, Content FROM PolicyDocuments WHERE Title LIKE @topic"
                },
                ["parameters"] = new
                {
                    type = "object",
                    description =
                        "A flat map from placeholder name to value. Declared placeholders: key (string, exact " +
                        "match against PolicyDocuments.`Key`) and topic (string, contains search against " +
                        "PolicyDocuments.Title - supply the bare search term, do not add % wildcards yourself)."
                }
            },
            required = new[] { "queryTemplate", "parameters" }
        });

    public async Task<ChatToolResult> ExecuteAsync(string query, IReadOnlyDictionary<string, object?> boundParameters, CancellationToken cancellationToken = default)
    {
        var result = await SqlToolQueryExecutor.ExecuteAsync(context, query, boundParameters, cancellationToken);
        if (result.Rows.Count == 0)
            return ChatToolResult.NotFound("No policy content matched that query.");

        return ChatToolResult.Ok(new { rows = result.Rows, truncated = result.Truncated, rowCount = result.Rows.Count });
    }
}

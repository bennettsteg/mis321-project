using CraftStore.Web.Data;
using CraftStore.Web.Services.Chat.Tools.Sql;

namespace CraftStore.Web.Services.Chat.Tools;

/// <summary>
/// Answers exact-stock-quantity questions by letting the model author read-only SQL against a curated
/// Products(Name, Aisle, StockQuantity) schema (see <see cref="CraftStore.Web.Models.Product"/>). Manager-tier
/// only: exact stock counts are operational data, not something a Cashier or customer-facing identity should be
/// able to pull via chat, so the tier gate lives in <see cref="AllowedTiers"/> - enforced by
/// <see cref="ChatOrchestrationService"/> before this tool is even offered to the model, regardless of how a
/// lower-tier caller phrases the question. Replaces the old single-string-argument getProductStock tool (issue
/// #39); does not touch getProductInfo (issue #38's responsibility).
/// </summary>
public class InventoryTool(CraftStoreDbContext context) : IChatTool
{
    public string Name => "queryInventory";

    public IReadOnlyList<IdentityTier> AllowedTiers { get; } = [IdentityTier.Manager];

    public SqlToolContract Contract { get; } = new(
    [
        new SqlToolParameter("name", SqlParameterType.String, SqlParameterBindingMode.ContainsSearch)
    ]);

    public ChatToolDefinition GetDefinition() => new(
        Name,
        "Look up a product's exact stock quantity and aisle location. Manager-only. Author a single read-only " +
        "SQL query against the curated schema below; do not guess the quantity.",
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
                        "Products(Name, Aisle, StockQuantity) - one row per product. Reference the parameter as " +
                        "an @name placeholder; never inline a literal value. Example: SELECT Name, Aisle, " +
                        "StockQuantity FROM Products WHERE Name LIKE @name"
                },
                ["parameters"] = new
                {
                    type = "object",
                    description =
                        "A flat map from placeholder name to value. Declared placeholder: name (string, " +
                        "contains search against Products.Name - supply the bare search term, do not add % " +
                        "wildcards yourself)."
                }
            },
            required = new[] { "queryTemplate", "parameters" }
        });

    public async Task<ChatToolResult> ExecuteAsync(string query, IReadOnlyDictionary<string, object?> boundParameters, CancellationToken cancellationToken = default)
    {
        var result = await SqlToolQueryExecutor.ExecuteAsync(context, query, boundParameters, cancellationToken);
        if (result.Rows.Count == 0)
            return ChatToolResult.NotFound("No product matched that query.");

        return ChatToolResult.Ok(new { rows = result.Rows, truncated = result.Truncated, rowCount = result.Rows.Count });
    }
}

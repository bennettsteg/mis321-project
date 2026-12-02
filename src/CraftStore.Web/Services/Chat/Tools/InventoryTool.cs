using CraftStore.Web.Data;
using CraftStore.Web.Services.Chat.Tools.Sql;

namespace CraftStore.Web.Services.Chat.Tools;

/// <summary>
/// Exact stock counts via model-authored read-only SQL over Products(Name, Aisle, StockQuantity)
/// (<see cref="CraftStore.Web.Models.Product"/>). Manager only, since counts are operational data:
/// <see cref="ChatOrchestrationService"/> checks <see cref="AllowedTiers"/> before offering it, however a lower tier
/// phrases the question. Replaces getProductStock (issue #39).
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

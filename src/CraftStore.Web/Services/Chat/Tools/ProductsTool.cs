using CraftStore.Web.Data;
using CraftStore.Web.Services.Chat.Tools.Sql;

namespace CraftStore.Web.Services.Chat.Tools;

/// <summary>
/// "Where's X" / product lookups via model-authored read-only SQL over Products(Name, Price, Aisle, StockQuantity),
/// optionally joined to Categories(Name) (<see cref="CraftStore.Web.Models.Product"/>,
/// <see cref="CraftStore.Web.Models.Category"/>). StockQuantity is exposed because the validator rejects literals
/// (<see cref="SqlToolCallValidator"/>), so the model can't write "StockQuantity &gt; 0"; <see cref="ExecuteAsync"/>
/// redacts it to an InStock boolean, so exact counts stay Inventory-only (issue #39). Second <see cref="IChatTool"/>
/// (issue #38), replacing getProductInfo. All tiers.
/// </summary>
public class ProductsTool(CraftStoreDbContext context) : IChatTool
{
    public string Name => "queryProducts";

    public IReadOnlyList<IdentityTier> AllowedTiers { get; } =
        [IdentityTier.Guest, IdentityTier.Customer, IdentityTier.Cashier, IdentityTier.Manager];

    public SqlToolContract Contract { get; } = new(
    [
        new SqlToolParameter("name", SqlParameterType.String, SqlParameterBindingMode.ContainsSearch)
    ]);

    public ChatToolDefinition GetDefinition() => new(
        Name,
        "Look up a product's price, in-store aisle location, and whether it's in stock. Author a single " +
        "read-only SQL query against the curated schema below; do not guess the aisle.",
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
                        "Products(Name, Price, Aisle, StockQuantity) - one row per product, optionally joined to " +
                        "Categories(Name) via Products.CategoryId = Categories.Id if you need the category name. " +
                        "You will never see the exact StockQuantity value in the results - it is converted " +
                        "automatically to a simple yes/no InStock flag, so select it if you need stock status. " +
                        "Reference the search term as the @name placeholder; never inline a literal value. " +
                        "Example: SELECT Name, Price, Aisle, StockQuantity FROM Products WHERE Name LIKE @name"
                },
                ["parameters"] = new
                {
                    type = "object",
                    description =
                        "A flat map from placeholder name to value. Declared placeholder: name (string, contains " +
                        "search against Products.Name - supply the bare search term, do not add % wildcards " +
                        "yourself)."
                }
            },
            required = new[] { "queryTemplate", "parameters" }
        });

    public async Task<ChatToolResult> ExecuteAsync(string query, IReadOnlyDictionary<string, object?> boundParameters, CancellationToken cancellationToken = default)
    {
        var result = await SqlToolQueryExecutor.ExecuteAsync(context, query, boundParameters, cancellationToken);
        if (result.Rows.Count == 0)
            return ChatToolResult.NotFound("No product matched that search.");

        var rows = result.Rows.Select(RedactStockQuantity).ToList();
        return ChatToolResult.Ok(new { rows, truncated = result.Truncated, rowCount = rows.Count });
    }

    /// <summary>
    /// Replaces a selected StockQuantity column with an InStock boolean before the model sees it, so exact counts
    /// never leak (issue #39). Enforced in code, not by instruction, because the model needs the raw column to
    /// filter on stock (literals are rejected by <see cref="SqlToolCallValidator"/>).
    /// </summary>
    private static Dictionary<string, object?> RedactStockQuantity(Dictionary<string, object?> row)
    {
        var stockKey = row.Keys.FirstOrDefault(k => string.Equals(k, "StockQuantity", StringComparison.OrdinalIgnoreCase));
        if (stockKey is null)
            return row;

        var redacted = new Dictionary<string, object?>(row);
        var quantity = redacted[stockKey];
        redacted.Remove(stockKey);
        redacted["InStock"] = quantity is not null && Convert.ToInt64(quantity) > 0;
        return redacted;
    }
}

using CraftStore.Web.Data;
using CraftStore.Web.Services.Chat.Tools.Sql;

namespace CraftStore.Web.Services.Chat.Tools;

/// <summary>
/// Answers "where's X" / product-lookup questions by letting the model author read-only SQL against a curated
/// Products(Name, Price, Aisle, StockQuantity) schema, optionally joined to Categories(Name) (see
/// <see cref="CraftStore.Web.Models.Product"/> and <see cref="CraftStore.Web.Models.Category"/>). StockQuantity
/// is offered as a column so the model can reference it at all (the validator rejects every inline literal -
/// see <see cref="SqlToolCallValidator"/> - so the model cannot author its own "StockQuantity &gt; 0" expression),
/// but <see cref="ExecuteAsync"/> redacts any selected StockQuantity column server-side into a simple InStock
/// boolean before the model ever sees a row - the exact count is never exposed; that's Inventory-tool-only
/// (issue #39). Proves the self-registering <see cref="IChatTool"/> framework's second real tool (issue #38) and
/// replaces the old single-string-argument getProductInfo tool. Allowed for every identity tier, now including
/// Cashier.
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
    /// If the model's query selected the real StockQuantity column, replaces it with a derived InStock boolean
    /// before the row ever reaches the model - the exact count is never exposed (issue #39 territory). This is
    /// enforced here in code rather than left to the model's instruction-following, because
    /// <see cref="SqlToolCallValidator"/> rejects inline literals, so the model has no way to author its own
    /// "StockQuantity &gt; 0" expression and must be offered the raw column to filter/select on stock at all.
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

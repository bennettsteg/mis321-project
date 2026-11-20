using CraftStore.Web.Data;
using CraftStore.Web.Services.Chat.Tools.Sql;

namespace CraftStore.Web.Services.Chat.Tools;

/// <summary>
/// Lets a signed-in Customer ask the AI Chat Assistant about their own Orders - status, items, and totals - via
/// model-authored SQL over a curated Orders/OrderItems schema (issue #40). The scoping key is the authenticated
/// Customer's own id: the model may reference it in its query template as the <c>@customerId</c> placeholder,
/// but <see cref="Contract"/> declares it <see cref="SqlParameterBindingMode.SystemReserved"/>, so
/// <see cref="SqlToolCallValidator"/> rejects outright any attempt by the model to supply a value for it
/// (including a different Customer's id) - that rejection happens before this tool ever runs. The real value is
/// always substituted server-side by <see cref="CraftStore.Web.Services.Chat.ChatOrchestrationService"/> from the
/// Customer cookie's NameIdentifier claim (resolved in <see cref="CraftStore.Web.Controllers.ChatController"/>) -
/// never from anything the model writes.
///
/// As defense in depth against a query that simply omits any Customer filter (and so would return every
/// Customer's Orders, even though it never claimed a specific wrong id), <see cref="ExecuteAsync"/> itself
/// refuses to run any query that doesn't reference the <c>@customerId</c> placeholder at all - the validator
/// alone only guarantees the placeholder's *value* is trustworthy, not that the query actually uses it.
///
/// Available to the Customer tier only - see issue #41 for the separate Guest, confirmation-code-scoped variant.
/// </summary>
public class OrdersCustomerTool(CraftStoreDbContext context) : IChatTool
{
    public string Name => "queryMyOrders";

    public IReadOnlyList<IdentityTier> AllowedTiers { get; } = [IdentityTier.Customer];

    public SqlToolContract Contract { get; } = new(
    [
        new SqlToolParameter(ChatSystemReservedParameterNames.CustomerId, SqlParameterType.Integer, SqlParameterBindingMode.SystemReserved),
        new SqlToolParameter("confirmationCode", SqlParameterType.String, SqlParameterBindingMode.ExactMatch),
        new SqlToolParameter("status", SqlParameterType.String, SqlParameterBindingMode.ExactMatch)
    ]);

    public ChatToolDefinition GetDefinition() => new(
        Name,
        "Look up the signed-in Customer's own Orders: status, items, and totals. Author a single read-only SQL " +
        "query against the curated schema below, always scoped to the caller; use this to answer order-status " +
        "questions instead of guessing.",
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
                        "Orders(Id, ConfirmationCode, Channel, Status, PlacedAtUtc, Subtotal, ShippingFee, Tax, " +
                        "Total, CustomerId) - one row per Order; OrderItems(OrderId, ProductName, UnitPrice, " +
                        "Quantity, LineTotal) - one row per line item, join via OrderItems.OrderId = Orders.Id. " +
                        "Always filter by `Orders.CustomerId = @customerId`; that placeholder is bound " +
                        "automatically to the caller's own id - never supply a value for it yourself, and never " +
                        "attempt a different id. Example: SELECT o.ConfirmationCode, o.Status, o.Total, " +
                        "oi.ProductName, oi.Quantity FROM Orders o JOIN OrderItems oi ON oi.OrderId = o.Id " +
                        "WHERE o.CustomerId = @customerId"
                },
                ["parameters"] = new
                {
                    type = "object",
                    description =
                        "A flat map from placeholder name to value. Declared placeholders: customerId (system-" +
                        "reserved - never supply a value, it is bound automatically from the signed-in session), " +
                        "confirmationCode (string, exact match against Orders.ConfirmationCode, to ask about one " +
                        "specific Order), status (string, exact match against Orders.Status, e.g. \"Placed\" or " +
                        "\"Returned\")."
                }
            },
            required = new[] { "queryTemplate", "parameters" }
        });

    public async Task<ChatToolResult> ExecuteAsync(string query, IReadOnlyDictionary<string, object?> boundParameters, CancellationToken cancellationToken = default)
    {
        if (!query.Contains($"@{ChatSystemReservedParameterNames.CustomerId}", StringComparison.OrdinalIgnoreCase))
        {
            return ChatToolResult.NotFound(
                "The query was rejected: every Orders query must filter by the signed-in Customer's own id (@customerId).");
        }

        var result = await SqlToolQueryExecutor.ExecuteAsync(context, query, boundParameters, cancellationToken);
        if (result.Rows.Count == 0)
            return ChatToolResult.NotFound("No matching Orders were found for this Customer.");

        return ChatToolResult.Ok(new { rows = result.Rows, truncated = result.Truncated, rowCount = result.Rows.Count });
    }
}

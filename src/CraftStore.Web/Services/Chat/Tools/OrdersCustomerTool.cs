using CraftStore.Web.Data;
using CraftStore.Web.Models;
using CraftStore.Web.Services.Chat.Tools.Sql;

namespace CraftStore.Web.Services.Chat.Tools;

/// <summary>
/// A signed-in Customer's own Orders (status, items, totals) via model-authored SQL over Orders/OrderItems (issue
/// #40). The model may reference <c>@customerId</c>, but <see cref="Contract"/> marks it
/// <see cref="SqlParameterBindingMode.SystemReserved"/>, so <see cref="SqlToolCallValidator"/> rejects any
/// model-supplied value. <see cref="CraftStore.Web.Services.Chat.ChatOrchestrationService"/> substitutes it from the
/// Customer cookie's NameIdentifier claim (<see cref="CraftStore.Web.Controllers.ChatController"/>).
/// Defense in depth: a query omitting the Customer filter would return everyone's Orders, and the validator only
/// guarantees the value, not its use. So <see cref="ExecuteAsync"/> refuses queries without <c>@customerId</c>.
/// Customer tier only; Guests use the confirmation-code variant (issue #41).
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

        var result = await SqlToolQueryExecutor.ExecuteAsync(context, query, ResolveStatusParameter(boundParameters), cancellationToken);
        if (result.Rows.Count == 0)
            return ChatToolResult.NotFound("No matching Orders were found for this Customer.");

        var rows = result.Rows.Select(TranslateStatus).ToList();
        return ChatToolResult.Ok(new { rows, truncated = result.Truncated, rowCount = rows.Count });
    }

    /// <summary>
    /// <see cref="Models.Order.Status"/> is stored as its underlying int (no string conversion configured in
    /// <c>CraftStoreDbContext</c>), but the model is told "Placed"/"Returned" are valid <c>status</c> values
    /// (<see cref="GetDefinition"/>) and the raw SQL path has no EF enum materialization to translate it. Without
    /// this, `o.Status = @status` compares a status *name* against an int column and silently matches nothing (or
    /// worse, matches 0 for any non-numeric string MySQL coerces to zero) instead of filtering correctly.
    /// </summary>
    private static IReadOnlyDictionary<string, object?> ResolveStatusParameter(IReadOnlyDictionary<string, object?> boundParameters)
    {
        if (boundParameters.GetValueOrDefault("status") is not string statusName || !Enum.TryParse<OrderStatus>(statusName, ignoreCase: true, out var status))
            return boundParameters;

        var resolved = new Dictionary<string, object?>(boundParameters, StringComparer.OrdinalIgnoreCase) { ["status"] = (int)status };
        return resolved;
    }

    /// <summary>Converts a selected Status column back from its stored int to the enum name, for the same reason
    /// <see cref="ResolveStatusParameter"/> exists - without this the model (and so the visitor) sees "0" instead
    /// of "Placed".</summary>
    private static Dictionary<string, object?> TranslateStatus(Dictionary<string, object?> row)
    {
        var statusKey = row.Keys.FirstOrDefault(k => string.Equals(k, "Status", StringComparison.OrdinalIgnoreCase));
        if (statusKey is null || row[statusKey] is not { } rawStatus)
            return row;

        var translated = new Dictionary<string, object?>(row);
        translated[statusKey] = ((OrderStatus)Convert.ToInt32(rawStatus)).ToString();
        return translated;
    }
}

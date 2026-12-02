using CraftStore.Web.Data;
using CraftStore.Web.Services.Chat.Tools.Sql;

namespace CraftStore.Web.Services.Chat.Tools;

/// <summary>
/// Guest Order lookup by Order Confirmation Code, the same account-free key as "track my order"
/// (<see cref="CraftStore.Web.Services.Orders.OrderLookupService"/>). Model-authored read-only SQL over
/// Orders/OrderItems; the code is always an exact-match bound parameter, never a literal (issue #41).
/// Allowed for Guest and, since issue #43, Cashier and Manager (the Staff Portal "Orders" tool,
/// <see cref="CraftStore.Web.Services.Chat.ChatToolSets.ForStaffPortal"/>, for counter lookups). Equally safe for
/// them, as neither carries an ownership claim to check.
/// Never offer this to a logged-in Customer: with no ownership check, an obtained or guessed code would expose
/// another Customer's Order (issue #34, user story 19). Only <see cref="ChatOrchestrationService"/>'s
/// <see cref="AllowedTiers"/> check enforces this; the SQL deliberately has no CustomerId filter.
/// </summary>
public class OrdersGuestLookupTool(CraftStoreDbContext context) : IChatTool
{
    public string Name => "lookupOrderByConfirmationCode";

    public IReadOnlyList<IdentityTier> AllowedTiers { get; } =
        [IdentityTier.Guest, IdentityTier.Cashier, IdentityTier.Manager];

    public SqlToolContract Contract { get; } = new(
    [
        new SqlToolParameter("confirmationCode", SqlParameterType.String, SqlParameterBindingMode.ExactMatch)
    ]);

    public ChatToolDefinition GetDefinition() => new(
        Name,
        "Look up a Guest's Order status and items by its Order Confirmation Code. Author a single read-only SQL " +
        "query against the curated schema below; do not guess the order status.",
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
                        "Orders(ConfirmationCode, Channel, Status, PlacedAtUtc, Total) joined to " +
                        "OrderItems(ProductName, Quantity, UnitPrice, LineTotal) on OrderItems.OrderId = Orders.Id. " +
                        "Reference the confirmation code as the @confirmationCode placeholder; never inline a " +
                        "literal value. Example: SELECT o.ConfirmationCode, o.Status, o.PlacedAtUtc, o.Total, " +
                        "oi.ProductName, oi.Quantity FROM Orders o JOIN OrderItems oi ON oi.OrderId = o.Id WHERE " +
                        "o.ConfirmationCode = @confirmationCode"
                },
                ["parameters"] = new
                {
                    type = "object",
                    description =
                        "A flat map from placeholder name to value. Declared placeholders: confirmationCode " +
                        "(string, exact match against Orders.ConfirmationCode)."
                }
            },
            required = new[] { "queryTemplate", "parameters" }
        });

    public async Task<ChatToolResult> ExecuteAsync(string query, IReadOnlyDictionary<string, object?> boundParameters, CancellationToken cancellationToken = default)
    {
        var result = await SqlToolQueryExecutor.ExecuteAsync(context, query, boundParameters, cancellationToken);
        if (result.Rows.Count == 0)
            return ChatToolResult.NotFound("No order matched that confirmation code.");

        return ChatToolResult.Ok(new { rows = result.Rows, truncated = result.Truncated, rowCount = result.Rows.Count });
    }
}

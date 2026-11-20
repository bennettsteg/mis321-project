using CraftStore.Web.Data;
using CraftStore.Web.Services.Chat.Tools.Sql;

namespace CraftStore.Web.Services.Chat.Tools;

/// <summary>
/// Lets a Guest look up an Order's status by its Order Confirmation Code - the account-free lookup key already
/// used by the storefront's own "track my order" page (see <see cref="CraftStore.Web.Services.Orders.OrderLookupService"/>).
/// The model authors read-only SQL against a curated Orders/OrderItems schema; the confirmation code is always a
/// model-supplied, exact-match bound parameter - never a literal embedded in the query text (issue #41).
///
/// Allowed for the Guest tier, and - since issue #43 - the Cashier and Manager tiers too: at the Staff Portal
/// chat endpoint this is the "Orders" tool (see <see cref="CraftStore.Web.Services.Chat.ChatToolSets.ForStaffPortal"/>),
/// letting a Cashier or Manager look up any Order by its confirmation code the same way a customer-facing Guest
/// does - exactly the "look up an order at the counter" capability Staff need, and no less safe for them than
/// for a Guest, since neither identity carries an ownership claim this tool could check in the first place.
///
/// A logged-in Customer must never be offered this tool: since the confirmation code is the sole lookup key and
/// carries no ownership check of its own, letting a Customer invoke it would let them pull up another Customer's
/// Order just by having obtained or guessed its code (see issue #34's user story 19). That isolation is enforced
/// entirely by <see cref="ChatOrchestrationService"/> checking <see cref="AllowedTiers"/> before this tool is
/// ever offered or invoked - this tool's own SQL has no CustomerId filter, by design.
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

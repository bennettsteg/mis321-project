using CraftStore.Web.Data;
using CraftStore.Web.Services.Chat.Tools;

namespace CraftStore.Web.Services.Chat;

/// <summary>
/// The single place that decides which <see cref="IChatTool"/> instances each chat endpoint offers, each bound
/// to that endpoint's own read-only <see cref="CraftStoreDbContext"/> (issue #42/#43). This deliberately
/// replaces issue #37's flat, DI-discovered <c>IEnumerable&lt;IChatTool&gt;</c> registration: that shape gives
/// every tool exactly one instance for the whole app, which can't have two different instances of the same tool
/// type (e.g. <see cref="ProductsTool"/>) backed by two different connections. Per-tool identity-tier gating
/// (<see cref="IChatTool.AllowedTiers"/>) still happens entirely inside <see cref="ChatOrchestrationService"/>,
/// unchanged - this class only decides which tools are even in play for a given endpoint; which of those a given
/// caller may actually invoke is still resolved from their tier.
/// </summary>
public static class ChatToolSets
{
    /// <summary>
    /// The Storefront endpoint's (<c>/api/chat</c>) tool set: Products, Orders (Customer-scoped for a signed-in
    /// Customer, Guest confirmation-code lookup for a Guest - mutually exclusive via each tool's own
    /// <see cref="IChatTool.AllowedTiers"/>), and Policy. Deliberately never includes
    /// <see cref="InventoryTool"/> - Manager/Cashier tiers are not meaningful on this endpoint at all (see
    /// <see cref="CraftStore.Web.Controllers.ChatController"/>), so offering it here would be dead code, not a
    /// second line of defense.
    /// </summary>
    public static IReadOnlyList<IChatTool> ForStorefront(CraftStoreDbContext dbContext) =>
    [
        new ProductsTool(dbContext),
        new PolicyTool(dbContext),
        new OrdersCustomerTool(dbContext),
        new OrdersGuestLookupTool(dbContext)
    ];

    /// <summary>
    /// The Staff Portal endpoint's (<c>/api/admin/chat</c>) tool set: Products, Orders, Policy, and the
    /// Manager-only Inventory tool. Uses <see cref="OrdersGuestLookupTool"/> - the confirmation-code lookup, with
    /// no Customer-ownership filter baked into its SQL - as the "Orders" tool here, not
    /// <see cref="OrdersCustomerTool"/>: a Cashier/Manager has no signed-in Customer id of their own for that
    /// tool's SystemReserved <c>customerId</c> parameter to resolve to, whereas confirmation-code lookup is
    /// exactly the "look up any order for a customer at the counter" capability Staff need, and
    /// <see cref="OrdersGuestLookupTool.AllowedTiers"/> already permits Cashier and Manager for this reason.
    /// </summary>
    public static IReadOnlyList<IChatTool> ForStaffPortal(CraftStoreDbContext dbContext) =>
    [
        new ProductsTool(dbContext),
        new PolicyTool(dbContext),
        new InventoryTool(dbContext),
        new OrdersGuestLookupTool(dbContext)
    ];
}

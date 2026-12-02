using CraftStore.Web.Data;
using CraftStore.Web.Services.Chat.Tools;

namespace CraftStore.Web.Services.Chat;

/// <summary>
/// Sole decider of each chat endpoint's <see cref="IChatTool"/> instances, each bound to that endpoint's read-only
/// <see cref="CraftStoreDbContext"/> (issue #42/#43). Replaces issue #37's flat <c>IEnumerable&lt;IChatTool&gt;</c>
/// DI registration, which can't give two instances of a tool (e.g. <see cref="ProductsTool"/>) different
/// connections. Which offered tool a caller may invoke is still decided by <see cref="IChatTool.AllowedTiers"/> in
/// <see cref="ChatOrchestrationService"/>.
/// </summary>
public static class ChatToolSets
{
    /// <summary>
    /// <c>/api/chat</c> tools: Products, Orders (Customer-scoped or Guest code lookup, made exclusive by
    /// <see cref="IChatTool.AllowedTiers"/>) and Policy. Never <see cref="InventoryTool"/>: Staff tiers don't exist
    /// on this endpoint (<see cref="CraftStore.Web.Controllers.ChatController"/>), so it would be dead code.
    /// </summary>
    public static IReadOnlyList<IChatTool> ForStorefront(CraftStoreDbContext dbContext) =>
    [
        new ProductsTool(dbContext),
        new PolicyTool(dbContext),
        new OrdersCustomerTool(dbContext),
        new OrdersGuestLookupTool(dbContext)
    ];

    /// <summary>
    /// <c>/api/admin/chat</c> tools: Products, Orders, Policy and Manager-only Inventory. "Orders" is
    /// <see cref="OrdersGuestLookupTool"/>, not <see cref="OrdersCustomerTool"/>: Staff have no Customer id for
    /// <c>customerId</c>, and confirmation-code lookup is exactly looking up any order at the counter (its
    /// <see cref="OrdersGuestLookupTool.AllowedTiers"/> includes Cashier and Manager).
    /// </summary>
    public static IReadOnlyList<IChatTool> ForStaffPortal(CraftStoreDbContext dbContext) =>
    [
        new ProductsTool(dbContext),
        new PolicyTool(dbContext),
        new InventoryTool(dbContext),
        new OrdersGuestLookupTool(dbContext)
    ];
}

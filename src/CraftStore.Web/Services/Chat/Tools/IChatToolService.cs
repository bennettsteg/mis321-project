namespace CraftStore.Web.Services.Chat.Tools;

/// <summary>
/// The pre-#37 hand-written tool handlers. GetReturnPolicyAsync is removed here - the Policy tool (see
/// <see cref="PolicyTool"/>) now answers return/exchange policy questions through the self-registering
/// <see cref="IChatTool"/> framework instead. GetProductStockAsync is removed here too - the Inventory tool
/// (see <see cref="InventoryTool"/>) now answers exact-stock-quantity questions, Manager-tier only, through
/// that same framework (issue #39). The remaining method is not currently reachable from chat:
/// <see cref="ChatOrchestrationService"/> dispatches only through <see cref="IChatTool"/> now, and the
/// Products tool that will replace it under that interface is issue #38's scope.
/// </summary>
public interface IChatToolService
{
    Task<ChatToolResult> GetProductInfoAsync(string name);
}

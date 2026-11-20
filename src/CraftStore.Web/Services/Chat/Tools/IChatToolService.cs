namespace CraftStore.Web.Services.Chat.Tools;

/// <summary>
/// The pre-#37 hand-written tool handlers. GetReturnPolicyAsync is removed here - the Policy tool (see
/// <see cref="PolicyTool"/>) now answers return/exchange policy questions through the self-registering
/// <see cref="IChatTool"/> framework instead. The two remaining methods are not currently reachable from chat:
/// <see cref="ChatOrchestrationService"/> dispatches only through <see cref="IChatTool"/> now, and the
/// Products/Inventory tools that will replace these methods under that interface are issues #38/#39's scope.
/// </summary>
public interface IChatToolService
{
    Task<ChatToolResult> GetProductInfoAsync(string name);
    Task<ChatToolResult> GetProductStockAsync(string name);
}

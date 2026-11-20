namespace CraftStore.Web.Services.Chat.Tools;

/// <summary>
/// The pre-#37 hand-written tool handlers. GetReturnPolicyAsync is removed here - the Policy tool (see
/// <see cref="PolicyTool"/>) now answers return/exchange policy questions through the self-registering
/// <see cref="IChatTool"/> framework instead. GetProductInfoAsync is removed too - the Products tool (see
/// <see cref="ProductsTool"/>) now answers "where's X" / product-lookup questions the same way (issue #38). The
/// one remaining method is not currently reachable from chat: <see cref="ChatOrchestrationService"/> dispatches
/// only through <see cref="IChatTool"/> now, and the Inventory tool that will replace it under that interface is
/// issue #39's scope.
/// </summary>
public interface IChatToolService
{
    Task<ChatToolResult> GetProductStockAsync(string name);
}

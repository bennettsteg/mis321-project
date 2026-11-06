namespace CraftStore.Web.Services.Chat.Tools;

public interface IChatToolService
{
    Task<ChatToolResult> GetProductInfoAsync(string name);
    Task<ChatToolResult> GetProductStockAsync(string name);
    Task<ChatToolResult> GetReturnPolicyAsync(string topic);
}

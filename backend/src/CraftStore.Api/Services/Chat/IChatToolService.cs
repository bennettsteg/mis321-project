namespace CraftStore.Api.Services.Chat;

public interface IChatToolService
{
    Task<ChatToolResult> GetProductInfoAsync(string name);
    Task<ChatToolResult> GetProductStockAsync(string name);
    Task<ChatToolResult> GetReturnPolicyAsync(string topic);
}

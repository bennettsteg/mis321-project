namespace CraftStore.Web.Services.Chat;

public interface IChatOrchestrationService
{
    Task<string> GetReplyAsync(IdentityTier tier, string userMessage, IReadOnlyList<ChatMessage> history, CancellationToken cancellationToken = default);
}

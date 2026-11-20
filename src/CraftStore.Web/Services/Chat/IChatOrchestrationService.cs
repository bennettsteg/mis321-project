using CraftStore.Web.Services.Chat.Providers;
namespace CraftStore.Web.Services.Chat;

public interface IChatOrchestrationService
{
    /// <summary>
    /// <paramref name="customerId"/> is the authenticated Customer's own id (resolved server-side in
    /// <see cref="CraftStore.Web.Controllers.ChatController"/> from the Customer cookie's NameIdentifier claim -
    /// never from anything the caller's request body supplies). It is only meaningful when <paramref name="tier"/>
    /// is <see cref="IdentityTier.Customer"/>; the orchestration layer uses it to substitute the real value for
    /// any <c>SystemReserved</c> parameter a Customer-scoped tool declares (issue #40) - see
    /// <see cref="ChatOrchestrationService"/>.
    /// </summary>
    Task<string> GetReplyAsync(IdentityTier tier, string userMessage, IReadOnlyList<ChatMessage> history, CancellationToken cancellationToken = default, int? customerId = null);
}

using CraftStore.Web.Services.Chat.Providers;
namespace CraftStore.Web.Services.Chat;

public interface IChatOrchestrationService
{
    /// <summary>
    /// <paramref name="customerId"/> is the Customer's id from the cookie
    /// (<see cref="CraftStore.Web.Controllers.ChatController"/>), never the request body. Only meaningful when
    /// <paramref name="tier"/> is <see cref="IdentityTier.Customer"/>; fills tools' <c>SystemReserved</c> parameters
    /// (issue #40, <see cref="ChatOrchestrationService"/>).
    /// </summary>
    Task<string> GetReplyAsync(IdentityTier tier, string userMessage, IReadOnlyList<ChatMessage> history, CancellationToken cancellationToken = default, int? customerId = null);
}

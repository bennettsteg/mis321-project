using CraftStore.Api.Contracts.Chat;
using CraftStore.Api.Models;
using CraftStore.Api.Services.Auth;
using CraftStore.Api.Services.Chat;
using Microsoft.AspNetCore.Mvc;

namespace CraftStore.Api.Controllers;

[ApiController]
[Route("api/chat")]
public class ChatController(IChatOrchestrationService orchestration) : ControllerBase
{
    [HttpPost]
    public async Task<ActionResult<ChatResponseDto>> Send(ChatRequestDto request, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request.Message))
            return BadRequest(new { message = "Message is required." });

        var tier = ResolveTier();
        var history = (request.History ?? [])
            .Select(turn => turn.Role.Equals("assistant", StringComparison.OrdinalIgnoreCase)
                ? ChatMessage.Assistant(turn.Content)
                : ChatMessage.User(turn.Content))
            .ToList();

        var reply = await orchestration.GetReplyAsync(tier, request.Message, history, cancellationToken);
        return Ok(new ChatResponseDto(reply));
    }

    private IdentityTier ResolveTier()
    {
        if (User.Identity?.IsAuthenticated != true)
            return IdentityTier.Guest;

        var tierClaim = User.FindFirst(ChatIdentityClaims.Tier)?.Value;

        if (tierClaim == ChatIdentityClaims.TierStaff)
        {
            var roleClaim = User.FindFirst(ChatIdentityClaims.Role)?.Value;
            return roleClaim == nameof(StaffRole.Manager) ? IdentityTier.Manager : IdentityTier.Customer;
        }

        if (tierClaim == ChatIdentityClaims.TierCustomer)
            return IdentityTier.Customer;

        return IdentityTier.Guest;
    }
}

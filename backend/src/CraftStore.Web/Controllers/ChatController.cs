using CraftStore.Web.Contracts.Chat;
using CraftStore.Web.Models;
using CraftStore.Web.Services.Auth;
using CraftStore.Web.Services.Chat;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Mvc;

namespace CraftStore.Web.Controllers;

[ApiController]
[Route("api/chat")]
public class ChatController(IChatOrchestrationService orchestration) : ControllerBase
{
    [HttpPost]
    public async Task<ActionResult<ChatResponseDto>> Send(ChatRequestDto request, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request.Message))
            return BadRequest(new { message = "Message is required." });

        var tier = await ResolveTierAsync();
        var history = (request.History ?? [])
            .Select(turn => turn.Role.Equals("assistant", StringComparison.OrdinalIgnoreCase)
                ? ChatMessage.Assistant(turn.Content)
                : ChatMessage.User(turn.Content))
            .ToList();

        var reply = await orchestration.GetReplyAsync(tier, request.Message, history, cancellationToken);
        return Ok(new ChatResponseDto(reply));
    }

    /// <summary>
    /// Resolves the caller's tier from verified credentials only: the Customer cookie, or (until the Staff cookie
    /// scheme replaces it) the staff JWT bearer token. Nothing in the request body or headers can raise the tier.
    /// </summary>
    private async Task<IdentityTier> ResolveTierAsync()
    {
        var customer = await HttpContext.AuthenticateAsync(CustomerAuth.Scheme);
        if (customer.Succeeded && customer.Principal.FindFirst(ChatIdentityClaims.Tier)?.Value == ChatIdentityClaims.TierCustomer)
            return IdentityTier.Customer;

        var staff = await HttpContext.AuthenticateAsync(JwtBearerDefaults.AuthenticationScheme);
        if (staff.Succeeded && staff.Principal.FindFirst(ChatIdentityClaims.Tier)?.Value == ChatIdentityClaims.TierStaff)
        {
            var roleClaim = staff.Principal.FindFirst(ChatIdentityClaims.Role)?.Value;
            return roleClaim == nameof(StaffRole.Manager) ? IdentityTier.Manager : IdentityTier.Customer;
        }

        return IdentityTier.Guest;
    }
}

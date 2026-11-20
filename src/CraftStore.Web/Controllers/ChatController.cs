using CraftStore.Web.Contracts.Chat;
using CraftStore.Web.Models;
using CraftStore.Web.Services.Auth;
using CraftStore.Web.Services.Chat;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Mvc;
using CraftStore.Web.Services.Chat.Providers;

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
    /// Resolves the caller's tier from verified credentials only: the Staff cookie (Manager role = Manager tier,
    /// Cashier role = Cashier tier) or the Customer cookie. Nothing in the request body or headers can raise the tier.
    /// </summary>
    private async Task<IdentityTier> ResolveTierAsync()
    {
        var staff = await HttpContext.AuthenticateAsync(StaffAuth.Scheme);
        var staffSignedIn = staff.Succeeded && staff.Principal?.FindFirst(ChatIdentityClaims.Tier)?.Value == ChatIdentityClaims.TierStaff;
        if (staffSignedIn && staff.Principal!.IsInRole(nameof(StaffRole.Manager)))
            return IdentityTier.Manager;
        if (staffSignedIn && staff.Principal!.IsInRole(nameof(StaffRole.Cashier)))
            return IdentityTier.Cashier;

        var customer = await HttpContext.AuthenticateAsync(CustomerAuth.Scheme);
        var customerSignedIn = customer.Succeeded && customer.Principal?.FindFirst(ChatIdentityClaims.Tier)?.Value == ChatIdentityClaims.TierCustomer;

        return customerSignedIn ? IdentityTier.Customer : IdentityTier.Guest;
    }
}

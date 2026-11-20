using System.Security.Claims;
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

        var (tier, customerId) = await ResolveIdentityAsync();
        var history = (request.History ?? [])
            .Select(turn => turn.Role.Equals("assistant", StringComparison.OrdinalIgnoreCase)
                ? ChatMessage.Assistant(turn.Content)
                : ChatMessage.User(turn.Content))
            .ToList();

        var reply = await orchestration.GetReplyAsync(tier, request.Message, history, cancellationToken, customerId);
        return Ok(new ChatResponseDto(reply));
    }

    /// <summary>
    /// Resolves the caller's tier - and, for a signed-in Customer, their own Customer id - from verified
    /// credentials only: the Staff cookie (Manager role = Manager tier, Cashier role = Cashier tier) or the
    /// Customer cookie. Nothing in the request body or headers can raise the tier or supply a customer id; the
    /// id is always read from the Customer cookie's NameIdentifier claim, the same claim
    /// <see cref="CustomerAuth.SignInAsync"/> stamps from <c>Customer.Id</c> at login. This is the sole source
    /// <see cref="ChatOrchestrationService"/> uses to substitute a Customer-scoped tool's SystemReserved
    /// customerId parameter (issue #40) - the model's tool-call arguments are never trusted for it.
    /// </summary>
    private async Task<(IdentityTier Tier, int? CustomerId)> ResolveIdentityAsync()
    {
        var staff = await HttpContext.AuthenticateAsync(StaffAuth.Scheme);
        var staffSignedIn = staff.Succeeded && staff.Principal?.FindFirst(ChatIdentityClaims.Tier)?.Value == ChatIdentityClaims.TierStaff;
        if (staffSignedIn && staff.Principal!.IsInRole(nameof(StaffRole.Manager)))
            return (IdentityTier.Manager, null);
        if (staffSignedIn && staff.Principal!.IsInRole(nameof(StaffRole.Cashier)))
            return (IdentityTier.Cashier, null);

        var customer = await HttpContext.AuthenticateAsync(CustomerAuth.Scheme);
        var customerSignedIn = customer.Succeeded && customer.Principal?.FindFirst(ChatIdentityClaims.Tier)?.Value == ChatIdentityClaims.TierCustomer;
        if (!customerSignedIn)
            return (IdentityTier.Guest, null);

        var customerId = customer.Principal?.FindFirst(ClaimTypes.NameIdentifier)?.Value is { } rawCustomerId
            && int.TryParse(rawCustomerId, out var parsedCustomerId)
            ? parsedCustomerId
            : (int?)null;

        return (IdentityTier.Customer, customerId);
    }
}

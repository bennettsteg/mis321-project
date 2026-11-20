using System.Security.Claims;
using CraftStore.Web.Contracts.Chat;
using CraftStore.Web.Services.Auth;
using CraftStore.Web.Services.Chat;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Mvc;
using CraftStore.Web.Services.Chat.Providers;

namespace CraftStore.Web.Controllers;

/// <summary>
/// The Storefront-facing chat endpoint - reachable by Guest and signed-in Customer visitors only. Offers exactly
/// Products, Orders (Customer-scoped for a signed-in Customer / Guest confirmation-code lookup for a Guest), and
/// Policy - never Inventory - via <see cref="IStorefrontChatOrchestrationService"/> (issue #43). The Staff cookie
/// is never consulted here at all: Cashier/Manager tiers are not meaningful on this endpoint, so a Staff member
/// hitting <c>/api/chat</c> is resolved exactly as if they held no Staff cookie - Guest, or Customer if (and only
/// if) they separately also hold a Customer cookie. The dedicated Staff Portal endpoint
/// (<see cref="Admin.AdminChatController"/>) is the only way to reach the Cashier/Manager tool set.
/// </summary>
[ApiController]
[Route("api/chat")]
public class ChatController(IStorefrontChatOrchestrationService orchestration) : ControllerBase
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
    /// Resolves the caller's tier - and, for a signed-in Customer, their own Customer id - from the Customer
    /// cookie alone (issue #43: this endpoint never authenticates against the Staff scheme at all). Nothing in
    /// the request body or headers can raise the tier or supply a customer id; the id is always read from the
    /// Customer cookie's NameIdentifier claim, the same claim <see cref="CustomerAuth.SignInAsync"/> stamps from
    /// <c>Customer.Id</c> at login. This is the sole source <see cref="ChatOrchestrationService"/> uses to
    /// substitute a Customer-scoped tool's SystemReserved customerId parameter (issue #40) - the model's
    /// tool-call arguments are never trusted for it.
    /// </summary>
    private async Task<(IdentityTier Tier, int? CustomerId)> ResolveIdentityAsync()
    {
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

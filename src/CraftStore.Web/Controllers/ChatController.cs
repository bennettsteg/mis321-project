using System.Security.Claims;
using CraftStore.Web.Contracts.Chat;
using CraftStore.Web.Services.Auth;
using CraftStore.Web.Services.Chat;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Mvc;
using CraftStore.Web.Services.Chat.Providers;

namespace CraftStore.Web.Controllers;

/// <summary>
/// Storefront chat endpoint for Guests and signed-in Customers. Offers Products, Orders (own Orders for a Customer,
/// confirmation-code lookup for a Guest) and Policy, never Inventory, via
/// <see cref="IStorefrontChatOrchestrationService"/> (issue #43). The Staff cookie is never read: Staff here are
/// just Guest or Customer. Cashier/Manager tools are only on <see cref="Admin.AdminChatController"/>.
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
    /// Resolves tier and Customer id from the Customer cookie only (issue #43); nothing in the body or headers can
    /// raise the tier or supply an id. The id is the NameIdentifier claim <see cref="CustomerAuth.SignInAsync"/>
    /// sets from <c>Customer.Id</c>, and is the only source <see cref="ChatOrchestrationService"/> uses for a tool's
    /// SystemReserved customerId (issue #40) - never the model's arguments.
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

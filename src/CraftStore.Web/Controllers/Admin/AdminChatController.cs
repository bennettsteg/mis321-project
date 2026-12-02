using System.Security.Claims;
using CraftStore.Web.Contracts.Chat;
using CraftStore.Web.Models;
using CraftStore.Web.Services.Chat;
using CraftStore.Web.Services.Chat.Providers;
using Microsoft.AspNetCore.Mvc;

namespace CraftStore.Web.Controllers.Admin;

/// <summary>
/// Staff Portal chat endpoint (issue #43). Inherits <see cref="AdminApiController"/>'s <c>StaffOnly</c> policy and
/// antiforgery check, so a Customer or missing cookie gets 401. Offers Products, Orders and Policy to Cashier and
/// Manager, plus Inventory to Manager only, via <see cref="IStaffPortalChatOrchestrationService"/> (see
/// <see cref="ChatToolSets.ForStaffPortal"/>).
///
/// Listed as <c>StaffOnly</c> in <c>AdminAuthorizationGuardTests.ExpectedPolicies</c> so it can't be left unguarded.
/// </summary>
[Route("api/admin/chat")]
public class AdminChatController(IStaffPortalChatOrchestrationService orchestration) : AdminApiController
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

    /// <summary>
    /// Cashier or Manager, from the Staff principal only (never the body or headers). <c>StaffOnly</c> on
    /// <see cref="AdminApiController"/> guarantees one of the two, so unlike <see cref="ChatController"/> there is
    /// no Guest/Customer fallback.
    /// </summary>
    private IdentityTier ResolveTier() =>
        User.IsInRole(nameof(StaffRole.Manager)) ? IdentityTier.Manager : IdentityTier.Cashier;
}

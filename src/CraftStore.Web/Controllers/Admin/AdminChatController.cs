using System.Security.Claims;
using CraftStore.Web.Contracts.Chat;
using CraftStore.Web.Models;
using CraftStore.Web.Services.Chat;
using CraftStore.Web.Services.Chat.Providers;
using Microsoft.AspNetCore.Mvc;

namespace CraftStore.Web.Controllers.Admin;

/// <summary>
/// The Staff-Portal-facing chat endpoint (issue #43) - inherits <see cref="AdminApiController"/>'s
/// <c>StaffOnly</c> policy and antiforgery validation, same as every other <c>/api/admin</c> endpoint, so only a
/// Staff cookie (Cashier or Manager role) can ever reach it; a Customer cookie, or no cookie at all, gets a 401
/// before this action ever runs. Offers exactly Products, Orders, Policy, and the Manager-only Inventory tool via
/// <see cref="IStaffPortalChatOrchestrationService"/> - the others are available to both Cashier and Manager, see
/// <see cref="ChatToolSets.ForStaffPortal"/>.
///
/// Listed in <c>AdminAuthorizationGuardTests.ExpectedPolicies</c> as <c>StaffOnly</c> so this endpoint can never
/// be left unguarded by accident.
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
    /// Resolves Cashier or Manager from the already-authenticated Staff principal - the <c>StaffOnly</c> policy
    /// on <see cref="AdminApiController"/> guarantees <see cref="ControllerBase.User"/> carries one of these two
    /// roles by the time this action runs, so there is no Guest/Customer fallback to consider here at all (unlike
    /// <see cref="ChatController"/>'s Storefront-side resolution). Nothing in the request body or headers is ever
    /// consulted.
    /// </summary>
    private IdentityTier ResolveTier() =>
        User.IsInRole(nameof(StaffRole.Manager)) ? IdentityTier.Manager : IdentityTier.Cashier;
}

using CraftStore.Web.Services.Chat.Providers;
using CraftStore.Web.Services.Chat.Tools;
using Microsoft.Extensions.Logging;

namespace CraftStore.Web.Services.Chat;

/// <summary>
/// The concrete <see cref="IStaffPortalChatOrchestrationService"/> registered in DI (issue #43) - the
/// Staff-Portal-context counterpart of <see cref="StorefrontChatOrchestrationService"/>, constructed with
/// <see cref="ChatToolSets.ForStaffPortal"/>'s tool set.
/// </summary>
public sealed class StaffPortalChatOrchestrationService(
    IChatModelClient modelClient, IReadOnlyList<IChatTool> tools, ILogger<ChatOrchestrationService> logger)
    : ChatOrchestrationService(modelClient, tools, logger), IStaffPortalChatOrchestrationService;

using CraftStore.Web.Services.Chat.Providers;
using CraftStore.Web.Services.Chat.Tools;
using Microsoft.Extensions.Logging;

namespace CraftStore.Web.Services.Chat;

/// <summary>
/// DI implementation of <see cref="IStaffPortalChatOrchestrationService"/> with
/// <see cref="ChatToolSets.ForStaffPortal"/>'s tools (issue #43).
/// </summary>
public sealed class StaffPortalChatOrchestrationService(
    IChatModelClient modelClient, IReadOnlyList<IChatTool> tools, ILogger<ChatOrchestrationService> logger)
    : ChatOrchestrationService(modelClient, tools, logger), IStaffPortalChatOrchestrationService;

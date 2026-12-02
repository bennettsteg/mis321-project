using CraftStore.Web.Services.Chat.Providers;
using CraftStore.Web.Services.Chat.Tools;
using Microsoft.Extensions.Logging;

namespace CraftStore.Web.Services.Chat;

/// <summary>
/// DI implementation of <see cref="IStorefrontChatOrchestrationService"/> (issue #43). Adds only the interface, so
/// <c>Program.cs</c> can register it with <see cref="ChatToolSets.ForStorefront"/>'s tools under a type only
/// <see cref="CraftStore.Web.Controllers.ChatController"/> uses.
/// </summary>
public sealed class StorefrontChatOrchestrationService(
    IChatModelClient modelClient, IReadOnlyList<IChatTool> tools, ILogger<ChatOrchestrationService> logger)
    : ChatOrchestrationService(modelClient, tools, logger), IStorefrontChatOrchestrationService;

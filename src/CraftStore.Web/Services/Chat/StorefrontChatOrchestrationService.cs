using CraftStore.Web.Services.Chat.Providers;
using CraftStore.Web.Services.Chat.Tools;
using Microsoft.Extensions.Logging;

namespace CraftStore.Web.Services.Chat;

/// <summary>
/// The concrete <see cref="IStorefrontChatOrchestrationService"/> registered in DI (issue #43) - adds nothing to
/// <see cref="ChatOrchestrationService"/> beyond declaring that interface, so it can be constructed (in
/// <c>Program.cs</c>) with <see cref="ChatToolSets.ForStorefront"/>'s tool set and registered under a service
/// type <see cref="CraftStore.Web.Controllers.ChatController"/> alone depends on.
/// </summary>
public sealed class StorefrontChatOrchestrationService(
    IChatModelClient modelClient, IReadOnlyList<IChatTool> tools, ILogger<ChatOrchestrationService> logger)
    : ChatOrchestrationService(modelClient, tools, logger), IStorefrontChatOrchestrationService;

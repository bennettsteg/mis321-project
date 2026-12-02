namespace CraftStore.Web.Services.Chat;

/// <summary>
/// Marker for the <c>/api/chat</c> orchestration instance (issue #43): <see cref="ChatOrchestrationService"/> with
/// <see cref="ChatToolSets.ForStorefront"/>'s tools on <see cref="CraftStore.Web.Data.ChatStorefrontDbContext"/>
/// (<c>craftstore_storefront_ro</c>, issue #42). The distinct service type means
/// <see cref="CraftStore.Web.Controllers.ChatController"/> can't accidentally resolve the Staff Portal instance, or
/// vice versa.
/// </summary>
public interface IStorefrontChatOrchestrationService : IChatOrchestrationService;

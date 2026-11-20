namespace CraftStore.Web.Services.Chat;

/// <summary>
/// Marker for the Storefront chat endpoint's (<c>/api/chat</c>) orchestration instance (issue #43). Same
/// <see cref="ChatOrchestrationService"/> logic as every other instance, but constructed with
/// <see cref="ChatToolSets.ForStorefront"/>'s tool set, each tool bound to
/// <see cref="CraftStore.Web.Data.ChatStorefrontDbContext"/> - so every tool call this instance executes runs
/// under the <c>craftstore_storefront_ro</c> MySQL account (issue #42). Exists purely so DI can register two
/// differently-configured <see cref="ChatOrchestrationService"/> instances under distinct service types:
/// <see cref="CraftStore.Web.Controllers.ChatController"/> depends on this interface specifically, never the
/// unqualified <see cref="IChatOrchestrationService"/>, so it can never accidentally resolve the Staff Portal
/// instance (or vice versa).
/// </summary>
public interface IStorefrontChatOrchestrationService : IChatOrchestrationService;

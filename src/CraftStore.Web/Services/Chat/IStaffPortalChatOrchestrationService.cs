namespace CraftStore.Web.Services.Chat;

/// <summary>
/// Staff-Portal-context counterpart of <see cref="IStorefrontChatOrchestrationService"/> (issue #43) - the
/// instance <see cref="CraftStore.Web.Controllers.Admin.AdminChatController"/> (<c>/api/admin/chat</c>) depends
/// on, constructed with <see cref="ChatToolSets.ForStaffPortal"/>'s tool set, each tool bound to
/// <see cref="CraftStore.Web.Data.ChatStaffPortalDbContext"/> (<c>craftstore_staffportal_ro</c>).
/// </summary>
public interface IStaffPortalChatOrchestrationService : IChatOrchestrationService;

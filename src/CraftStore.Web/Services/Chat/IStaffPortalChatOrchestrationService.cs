namespace CraftStore.Web.Services.Chat;

/// <summary>
/// Staff Portal counterpart of <see cref="IStorefrontChatOrchestrationService"/> (issue #43), used by
/// <see cref="CraftStore.Web.Controllers.Admin.AdminChatController"/>, with
/// <see cref="ChatToolSets.ForStaffPortal"/>'s tools on <see cref="CraftStore.Web.Data.ChatStaffPortalDbContext"/>
/// (<c>craftstore_staffportal_ro</c>).
/// </summary>
public interface IStaffPortalChatOrchestrationService : IChatOrchestrationService;

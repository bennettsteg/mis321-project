using Microsoft.EntityFrameworkCore;

namespace CraftStore.Web.Data;

/// <summary>
/// Staff Portal chat's <see cref="CraftStoreDbContext"/>, counterpart of <see cref="ChatStorefrontDbContext"/>,
/// using <c>ConnectionStrings:CraftStoreChatStaffPortalRo</c> (the <c>craftstore_staffportal_ro</c> account, issue
/// #42). Used by <see cref="CraftStore.Web.Services.Chat.ChatToolSets.ForStaffPortal"/>.
/// </summary>
public sealed class ChatStaffPortalDbContext(DbContextOptions<ChatStaffPortalDbContext> options) : CraftStoreDbContext(options);

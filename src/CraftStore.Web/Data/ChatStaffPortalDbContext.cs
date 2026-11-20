using Microsoft.EntityFrameworkCore;

namespace CraftStore.Web.Data;

/// <summary>
/// The Staff Portal chat endpoint's own <see cref="CraftStoreDbContext"/> - the Staff-Portal-context counterpart
/// of <see cref="ChatStorefrontDbContext"/>, pointed (via <c>AddDbContext&lt;ChatStaffPortalDbContext&gt;</c>) at
/// <c>ConnectionStrings:CraftStoreChatStaffPortalRo</c>, the <c>craftstore_staffportal_ro</c> MySQL account from
/// issue #42. See <see cref="CraftStore.Web.Services.Chat.ChatToolSets.ForStaffPortal"/> for where this is
/// actually used.
/// </summary>
public sealed class ChatStaffPortalDbContext(DbContextOptions<ChatStaffPortalDbContext> options) : CraftStoreDbContext(options);

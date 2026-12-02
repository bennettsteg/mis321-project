using Microsoft.EntityFrameworkCore;

namespace CraftStore.Web.Data;

/// <summary>
/// Storefront chat's <see cref="CraftStoreDbContext"/>: a distinct type only so
/// <c>AddDbContext&lt;ChatStorefrontDbContext&gt;</c> can use <c>ConnectionStrings:CraftStoreChatStorefrontRo</c>
/// (the <c>craftstore_storefront_ro</c> account, issue #42) instead of the privileged main connection. Same schema,
/// no extra members. Used by <see cref="CraftStore.Web.Services.Chat.ChatToolSets.ForStorefront"/>.
/// </summary>
public sealed class ChatStorefrontDbContext(DbContextOptions<ChatStorefrontDbContext> options) : CraftStoreDbContext(options);

using Microsoft.EntityFrameworkCore;

namespace CraftStore.Web.Data;

/// <summary>
/// The Storefront chat endpoint's own <see cref="CraftStoreDbContext"/> - a distinct CLR type purely so
/// <c>AddDbContext&lt;ChatStorefrontDbContext&gt;</c> can point it at its own connection string
/// (<c>ConnectionStrings:CraftStoreChatStorefrontRo</c>, the <c>craftstore_storefront_ro</c> MySQL account from
/// issue #42) independently of the app's main, privileged <see cref="CraftStoreDbContext"/> registration. Adds no
/// members of its own: every <see cref="Models"/> DbSet and <c>OnModelCreating</c> rule is inherited unchanged,
/// so this is schema-identical to the main context - only the backing connection differs. See
/// <see cref="CraftStore.Web.Services.Chat.ChatToolSets.ForStorefront"/> for where this is actually used.
/// </summary>
public sealed class ChatStorefrontDbContext(DbContextOptions<ChatStorefrontDbContext> options) : CraftStoreDbContext(options);

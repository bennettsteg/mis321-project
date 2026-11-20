using CraftStore.Web.Data;
using CraftStore.Web.Services.Chat;
using Microsoft.EntityFrameworkCore;

namespace CraftStore.Tests.Chat;

/// <summary>
/// Unit tests for <see cref="ChatToolSets"/> - the single place that curates which <see cref="IChatTool"/>
/// instances each chat endpoint offers (issue #43). No DI container, no real connection: each tool's
/// constructor only stores the <see cref="CraftStoreDbContext"/> it's given, so an unopened in-memory context is
/// enough to prove which tools are in each set.
/// </summary>
public class ChatToolSetsTests
{
    private static ChatStorefrontDbContext NewStorefrontContext() =>
        new(new DbContextOptionsBuilder<ChatStorefrontDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);

    private static ChatStaffPortalDbContext NewStaffPortalContext() =>
        new(new DbContextOptionsBuilder<ChatStaffPortalDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);

    [Fact]
    public void ForStorefront_OffersExactlyProductsOrdersAndPolicy_NeverInventory()
    {
        var tools = ChatToolSets.ForStorefront(NewStorefrontContext());

        var names = tools.Select(t => t.Name).ToHashSet();
        Assert.Equal(new HashSet<string> { "queryProducts", "queryPolicy", "queryMyOrders", "lookupOrderByConfirmationCode" }, names);
    }

    [Fact]
    public void ForStaffPortal_OffersExactlyProductsOrdersPolicyAndInventory_NeverTheCustomerScopedOrdersTool()
    {
        var tools = ChatToolSets.ForStaffPortal(NewStaffPortalContext());

        var names = tools.Select(t => t.Name).ToHashSet();
        Assert.Equal(new HashSet<string> { "queryProducts", "queryPolicy", "queryInventory", "lookupOrderByConfirmationCode" }, names);
    }
}

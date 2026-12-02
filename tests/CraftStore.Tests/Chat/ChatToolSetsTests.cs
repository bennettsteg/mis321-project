using CraftStore.Web.Data;
using CraftStore.Web.Services.Chat;
using Microsoft.EntityFrameworkCore;

namespace CraftStore.Tests.Chat;

/// <summary>
/// <see cref="ChatToolSets"/> (issue #43) tests. No DI or real connection: tool constructors only store the
/// <see cref="CraftStoreDbContext"/>, so an unopened in-memory one suffices.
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

using CraftStore.Web.Data;
using CraftStore.Web.Services.Orders;
using Microsoft.EntityFrameworkCore;

namespace CraftStore.Web.Services.Customers;

/// <summary>What Staff see for a Customer found by email: their name and their Orders, nothing else (ADR 0007).</summary>
public record CustomerOrdersView(string Name, IReadOnlyList<OrderSummary> Orders);

/// <summary>
/// Staff-side Customer Lookup. Exact email match only - no name search, partial match or listing - so the Users page
/// can't be used to browse or harvest Customers (ADR 0007).
/// </summary>
public interface ICustomerLookupService
{
    /// <summary>The Customer with exactly this email (case and surrounding spaces ignored), or null.</summary>
    Task<CustomerOrdersView?> FindByEmailAsync(string? email);
}

public class CustomerLookupService(CraftStoreDbContext db, IOrderLookupService orders) : ICustomerLookupService
{
    public async Task<CustomerOrdersView?> FindByEmailAsync(string? email)
    {
        // Registration stores emails trimmed and lower-cased (AuthService), so normalizing the same way makes the
        // match case-insensitive on every database provider.
        var normalized = email?.Trim().ToLowerInvariant();
        if (string.IsNullOrEmpty(normalized))
            return null;

        // Only the id and name are read: email, password hash and Cart are never loaded.
        var customer = await db.Customers
            .Where(c => c.Email == normalized)
            .Select(c => new { c.Id, c.Name })
            .SingleOrDefaultAsync();

        return customer is null
            ? null
            : new CustomerOrdersView(customer.Name, await orders.GetOrdersForCustomerAsync(customer.Id));
    }
}

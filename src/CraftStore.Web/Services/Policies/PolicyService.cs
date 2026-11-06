using CraftStore.Web.Contracts;
using CraftStore.Web.Data;
using Microsoft.EntityFrameworkCore;

namespace CraftStore.Web.Services.Policies;

public class PolicyService(CraftStoreDbContext context) : IPolicyService
{
    public async Task<IReadOnlyList<PolicyDto>> GetPoliciesAsync() =>
        await context.PolicyDocuments
            .OrderBy(p => p.Id)
            .Select(p => new PolicyDto(p.Key, p.Title, p.Content))
            .ToListAsync();
}

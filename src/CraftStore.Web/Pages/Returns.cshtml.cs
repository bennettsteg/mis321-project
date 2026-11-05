using CraftStore.Web.Contracts;
using CraftStore.Web.Services.Policies;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace CraftStore.Web.Pages;

/// <summary>
/// The Returns page: shows the store's return and exchange policies (read from PolicyDocument, the same
/// source the AI Chat Assistant uses) and explains how to start a return in store.
/// </summary>
public class ReturnsModel(IPolicyService policyService) : PageModel
{
    public IReadOnlyList<PolicyDto> Policies { get; private set; } = [];

    public async Task OnGetAsync() => Policies = await policyService.GetPoliciesAsync();
}

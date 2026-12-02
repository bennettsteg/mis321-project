using CraftStore.Web.Contracts;
using CraftStore.Web.Services.Policies;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace CraftStore.Web.Pages;

/// <summary>
/// Shows return/exchange policies (from PolicyDocument, the AI Chat Assistant's source) and how to start a return in
/// store.
/// </summary>
public class ReturnsModel(IPolicyService policyService) : PageModel
{
    public IReadOnlyList<PolicyDto> Policies { get; private set; } = [];

    public async Task OnGetAsync() => Policies = await policyService.GetPoliciesAsync();
}

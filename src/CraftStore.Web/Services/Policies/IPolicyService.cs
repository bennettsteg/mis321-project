using CraftStore.Web.Contracts;

namespace CraftStore.Web.Services.Policies;

/// <summary>
/// Store policy content (returns, exchanges), from the same PolicyDocument data as the AI Chat Assistant, so they
/// never disagree.
/// </summary>
public interface IPolicyService
{
    /// <summary>All policies in display order (returns first, then exchanges, then anything added later).</summary>
    Task<IReadOnlyList<PolicyDto>> GetPoliciesAsync();
}

using CraftStore.Web.Contracts;

namespace CraftStore.Web.Services.Policies;

/// <summary>
/// Reads store policy content (returns, exchanges) for the storefront. This is the same PolicyDocument
/// data the AI Chat Assistant's getReturnPolicy tool answers from, so the page and the assistant never disagree.
/// </summary>
public interface IPolicyService
{
    /// <summary>All policies in display order (returns first, then exchanges, then anything added later).</summary>
    Task<IReadOnlyList<PolicyDto>> GetPoliciesAsync();
}

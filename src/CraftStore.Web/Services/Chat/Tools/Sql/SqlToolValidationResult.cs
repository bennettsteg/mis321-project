namespace CraftStore.Web.Services.Chat.Tools.Sql;

/// <summary>
/// Validation outcome. On success <see cref="Query"/> and <see cref="BoundParameters"/> are ready; on failure
/// <see cref="FailureReason"/> says why.
/// </summary>
public sealed record SqlToolValidationResult(bool IsValid, string? FailureReason, string? Query = null, IReadOnlyDictionary<string, object?>? BoundParameters = null)
{
    public static SqlToolValidationResult Accept(string query, IReadOnlyDictionary<string, object?> boundParameters) => new(true, null, query, boundParameters);

    public static SqlToolValidationResult Reject(string reason) => new(false, reason);
}

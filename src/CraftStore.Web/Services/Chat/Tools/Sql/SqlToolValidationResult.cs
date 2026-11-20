namespace CraftStore.Web.Services.Chat.Tools.Sql;

/// <summary>
/// The outcome of validating a <see cref="SqlToolCallArguments"/> against a <see cref="SqlToolContract"/>.
/// On success, <see cref="Query"/> and <see cref="BoundParameters"/> are ready to execute; on failure,
/// <see cref="FailureReason"/> explains why the call was rejected.
/// </summary>
public sealed record SqlToolValidationResult(bool IsValid, string? FailureReason, string? Query = null, IReadOnlyDictionary<string, object?>? BoundParameters = null)
{
    public static SqlToolValidationResult Accept(string query, IReadOnlyDictionary<string, object?> boundParameters) => new(true, null, query, boundParameters);

    public static SqlToolValidationResult Reject(string reason) => new(false, reason);
}

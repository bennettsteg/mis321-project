namespace CraftStore.Web.Services.Chat.Tools.Sql;

/// <summary>
/// How a declared SQL tool parameter's value is produced and bound.
/// </summary>
public enum SqlParameterBindingMode
{
    /// <summary>The model-supplied value is bound to the placeholder as-is.</summary>
    ExactMatch,

    /// <summary>The model supplies the search term; the validator wraps it in `%` wildcards before binding. The model never writes wildcard syntax itself.</summary>
    ContainsSearch,

    /// <summary>The value is always substituted server-side (e.g. the caller's own identity). The model is never allowed to supply a value for this parameter.</summary>
    SystemReserved
}

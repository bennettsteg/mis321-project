namespace CraftStore.Web.Services.Chat.Tools.Sql;

/// <summary>
/// How a declared SQL tool parameter's value is produced and bound.
/// </summary>
public enum SqlParameterBindingMode
{
    /// <summary>The model-supplied value is bound to the placeholder as-is.</summary>
    ExactMatch,

    /// <summary>
    /// The model supplies the search term; the validator adds the `%` wildcards, so the model never writes them.
    /// </summary>
    ContainsSearch,

    /// <summary>Always filled server-side (e.g. caller identity); the model may never supply it.</summary>
    SystemReserved
}

namespace CraftStore.Web.Services.Chat.Tools.Sql;

/// <summary>
/// A single parameter declared by a SQL-authoring tool's contract: the placeholder name the model may
/// reference in its query template, the type its bound value is coerced to, and how its value is sourced.
/// </summary>
public sealed record SqlToolParameter(string Name, SqlParameterType Type, SqlParameterBindingMode BindingMode);

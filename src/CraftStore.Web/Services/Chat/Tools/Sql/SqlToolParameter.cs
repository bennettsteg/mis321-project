namespace CraftStore.Web.Services.Chat.Tools.Sql;

/// <summary>A contract parameter: placeholder name, bound value type and value source.</summary>
public sealed record SqlToolParameter(string Name, SqlParameterType Type, SqlParameterBindingMode BindingMode);

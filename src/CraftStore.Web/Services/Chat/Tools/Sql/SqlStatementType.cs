namespace CraftStore.Web.Services.Chat.Tools.Sql;

/// <summary>The SQL statement kind detected from the leading keyword of a tool-authored query.</summary>
public enum SqlStatementType
{
    Select,
    With,
    Insert,
    Update,
    Delete,
    Other
}

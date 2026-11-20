namespace CraftStore.Web.Services.Chat.Tools.Sql;

/// <summary>The CLR-ish data type a SQL tool parameter is bound as once validation accepts a value.</summary>
public enum SqlParameterType
{
    String,
    Integer,
    Decimal,
    Boolean,
    DateTime
}

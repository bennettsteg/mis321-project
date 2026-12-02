namespace CraftStore.Web.Services.Chat.Tools.Sql;

/// <summary>A SQL-authoring tool's contract: allowed statement types and placeholder parameters.</summary>
public sealed record SqlToolContract(IReadOnlyList<SqlToolParameter> Parameters, IReadOnlyList<SqlStatementType> AllowedStatementTypes)
{
    /// <summary>SELECT and WITH (CTE) by default; most tools are read-only.</summary>
    public static readonly IReadOnlyList<SqlStatementType> DefaultAllowedStatementTypes = [SqlStatementType.Select, SqlStatementType.With];

    public SqlToolContract(IReadOnlyList<SqlToolParameter> parameters) : this(parameters, DefaultAllowedStatementTypes)
    {
    }
}

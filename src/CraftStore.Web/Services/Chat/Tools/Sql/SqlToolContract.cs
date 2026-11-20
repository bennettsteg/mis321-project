namespace CraftStore.Web.Services.Chat.Tools.Sql;

/// <summary>
/// The declared contract for one SQL-authoring chat tool: the statement types it permits the model to submit,
/// and the parameters the model is allowed to reference as placeholders in its query template.
/// </summary>
public sealed record SqlToolContract(IReadOnlyList<SqlToolParameter> Parameters, IReadOnlyList<SqlStatementType> AllowedStatementTypes)
{
    /// <summary>Most tools are read-only; SELECT and WITH (common-table-expression) statements are allowed unless a tool opts into more.</summary>
    public static readonly IReadOnlyList<SqlStatementType> DefaultAllowedStatementTypes = [SqlStatementType.Select, SqlStatementType.With];

    public SqlToolContract(IReadOnlyList<SqlToolParameter> parameters) : this(parameters, DefaultAllowedStatementTypes)
    {
    }
}

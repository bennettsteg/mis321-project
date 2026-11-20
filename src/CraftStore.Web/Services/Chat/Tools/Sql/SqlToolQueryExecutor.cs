using Microsoft.EntityFrameworkCore;

namespace CraftStore.Web.Services.Chat.Tools.Sql;

/// <summary>
/// Shared ADO.NET execution for an already-validated SQL-authoring tool call. Every <see cref="IChatTool"/>
/// implementation's <c>ExecuteAsync</c> should delegate here rather than re-implementing row-capping,
/// statement-timeout, and parameter-binding mechanics itself - this is how issue #37's cross-cutting row cap
/// and statement timeout apply uniformly across every current and future SQL-authoring tool without being
/// duplicated per tool.
///
/// Every parameter is bound as a real <see cref="System.Data.Common.DbParameter"/> - never string
/// concatenation. The query text is the model-authored, already-validated template; only the parameter values
/// are supplied separately and bound by the ADO.NET provider underneath the given <see cref="DbContext"/>.
/// </summary>
public static class SqlToolQueryExecutor
{
    /// <summary>Server-side cap on rows returned to the model from any single tool call.</summary>
    public const int MaxRows = 50;

    /// <summary>Statement timeout applied to every tool-authored query.</summary>
    public static readonly TimeSpan StatementTimeout = TimeSpan.FromSeconds(5);

    public static async Task<SqlToolQueryResult> ExecuteAsync(
        DbContext context,
        string query,
        IReadOnlyDictionary<string, object?> boundParameters,
        CancellationToken cancellationToken = default)
    {
        await context.Database.OpenConnectionAsync(cancellationToken);
        try
        {
            var connection = context.Database.GetDbConnection();

            using var command = connection.CreateCommand();
            command.CommandText = query;
            command.CommandTimeout = (int)Math.Ceiling(StatementTimeout.TotalSeconds);

            foreach (var (name, value) in boundParameters)
            {
                var parameter = command.CreateParameter();
                parameter.ParameterName = name;
                parameter.Value = value ?? DBNull.Value;
                command.Parameters.Add(parameter);
            }

            using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            timeoutCts.CancelAfter(StatementTimeout);

            var rows = new List<Dictionary<string, object?>>();
            var truncated = false;

            await using var reader = await command.ExecuteReaderAsync(timeoutCts.Token);
            while (await reader.ReadAsync(timeoutCts.Token))
            {
                if (rows.Count == MaxRows)
                {
                    truncated = true;
                    break;
                }

                var row = new Dictionary<string, object?>();
                for (var i = 0; i < reader.FieldCount; i++)
                {
                    row[reader.GetName(i)] = reader.IsDBNull(i) ? null : reader.GetValue(i);
                }

                rows.Add(row);
            }

            return new SqlToolQueryResult(rows, truncated);
        }
        finally
        {
            await context.Database.CloseConnectionAsync();
        }
    }
}

using System.Globalization;
using System.Text;

namespace CraftStore.Web.Services.Chat.Tools.Sql;

/// <summary>
/// Validates a model-authored <see cref="SqlToolCallArguments"/> against a tool's <see cref="SqlToolContract"/>
/// before execution. This is the code-layer guardrail described in ADR 0003's SQL-authoring redesign: it never
/// executes the query itself, it only decides whether the submitted query template and parameters are safe to run.
/// </summary>
public static class SqlToolCallValidator
{
    public static SqlToolValidationResult Validate(SqlToolCallArguments call, SqlToolContract contract)
    {
        var tokens = SqlTokenizer.Tokenize(call.QueryTemplate);

        var statements = SplitStatements(tokens);
        if (statements.Count != 1)
        {
            return SqlToolValidationResult.Reject($"The query must contain exactly one SQL statement; found {statements.Count}.");
        }

        var statementTokens = statements[0];
        var statementType = DetectStatementType(statementTokens);
        if (!contract.AllowedStatementTypes.Contains(statementType))
        {
            return SqlToolValidationResult.Reject($"Statement type '{statementType}' is not allowed for this tool.");
        }

        var literal = statementTokens.FirstOrDefault(t => t.Kind is SqlTokenKind.StringLiteral or SqlTokenKind.NumericLiteral);
        if (literal is not null)
        {
            return SqlToolValidationResult.Reject($"The query contains an inline literal ('{literal.Text}'); use a placeholder and supply the value as a parameter instead.");
        }

        // Rejects every bare AS token, which also forbids `WITH name AS (...)` CTEs - none of the current tools'
        // contracts allow SqlStatementType.With in practice, so this is safe today; a future CTE-using tool would
        // need this revisited to distinguish a CTE's AS from a column alias's AS.
        if (statementTokens.Any(t => t.Kind == SqlTokenKind.Word && string.Equals(t.Text, "AS", StringComparison.OrdinalIgnoreCase)))
        {
            return SqlToolValidationResult.Reject("Column aliases are not permitted; select columns by their real names so a tool's output columns stay predictable.");
        }

        var contractParameters = contract.Parameters.ToDictionary(p => p.Name, StringComparer.OrdinalIgnoreCase);

        var placeholderNames = statementTokens.Where(t => t.Kind == SqlTokenKind.Placeholder).Select(t => t.Text).Distinct(StringComparer.OrdinalIgnoreCase);
        foreach (var placeholderName in placeholderNames)
        {
            if (!contractParameters.ContainsKey(placeholderName))
            {
                return SqlToolValidationResult.Reject($"The query references placeholder '@{placeholderName}', which is not declared by this tool's parameter contract.");
            }
        }

        foreach (var suppliedName in call.Parameters.Keys)
        {
            if (!contractParameters.TryGetValue(suppliedName, out var declared))
            {
                return SqlToolValidationResult.Reject($"Parameter '{suppliedName}' is not declared by this tool's parameter contract.");
            }

            if (declared.BindingMode == SqlParameterBindingMode.SystemReserved)
            {
                return SqlToolValidationResult.Reject($"Parameter '{suppliedName}' is system-reserved; the model may not supply a value for it.");
            }
        }

        var bound = new Dictionary<string, object?>(StringComparer.OrdinalIgnoreCase);
        foreach (var (suppliedName, rawValue) in call.Parameters)
        {
            var declared = contractParameters[suppliedName];

            if (declared.BindingMode == SqlParameterBindingMode.ContainsSearch)
            {
                var text = rawValue?.ToString() ?? string.Empty;
                if (text.Contains('%'))
                {
                    return SqlToolValidationResult.Reject($"Parameter '{suppliedName}' may not contain wildcard characters; wildcards are added by code, not the model.");
                }

                bound[suppliedName] = $"%{text}%";
                continue;
            }

            if (!TryCoerce(rawValue, declared.Type, out var coerced))
            {
                return SqlToolValidationResult.Reject($"Parameter '{suppliedName}' value is not a valid {declared.Type}.");
            }

            bound[suppliedName] = coerced;
        }

        return SqlToolValidationResult.Accept(call.QueryTemplate, bound);
    }

    private static List<List<SqlToken>> SplitStatements(IReadOnlyList<SqlToken> tokens)
    {
        var statements = new List<List<SqlToken>>();
        var current = new List<SqlToken>();

        foreach (var token in tokens)
        {
            if (token.Kind == SqlTokenKind.Semicolon)
            {
                if (current.Count > 0)
                {
                    statements.Add(current);
                    current = [];
                }
                continue;
            }

            current.Add(token);
        }

        if (current.Count > 0)
        {
            statements.Add(current);
        }

        return statements;
    }

    private static SqlStatementType DetectStatementType(IReadOnlyList<SqlToken> statementTokens)
    {
        var first = statementTokens.FirstOrDefault(t => t.Kind == SqlTokenKind.Word);
        if (first is null)
        {
            return SqlStatementType.Other;
        }

        return first.Text.ToUpperInvariant() switch
        {
            "SELECT" => SqlStatementType.Select,
            "WITH" => SqlStatementType.With,
            "INSERT" => SqlStatementType.Insert,
            "UPDATE" => SqlStatementType.Update,
            "DELETE" => SqlStatementType.Delete,
            _ => SqlStatementType.Other
        };
    }

    private static bool TryCoerce(object? value, SqlParameterType type, out object? coerced)
    {
        coerced = null;
        if (value is null)
        {
            return true;
        }

        try
        {
            coerced = type switch
            {
                SqlParameterType.String => value as string ?? Convert.ToString(value, CultureInfo.InvariantCulture),
                SqlParameterType.Integer => value switch
                {
                    int i => i,
                    long l => checked((int)l),
                    string s => int.Parse(s, CultureInfo.InvariantCulture),
                    _ => Convert.ToInt32(value, CultureInfo.InvariantCulture)
                },
                SqlParameterType.Decimal => value switch
                {
                    decimal d => d,
                    string s => decimal.Parse(s, CultureInfo.InvariantCulture),
                    _ => Convert.ToDecimal(value, CultureInfo.InvariantCulture)
                },
                SqlParameterType.Boolean => value switch
                {
                    bool b => b,
                    string s => bool.Parse(s),
                    _ => Convert.ToBoolean(value, CultureInfo.InvariantCulture)
                },
                SqlParameterType.DateTime => value switch
                {
                    DateTime dt => dt,
                    string s => DateTime.Parse(s, CultureInfo.InvariantCulture),
                    _ => Convert.ToDateTime(value, CultureInfo.InvariantCulture)
                },
                _ => value
            };
            return true;
        }
        catch (Exception ex) when (ex is FormatException or OverflowException or InvalidCastException)
        {
            return false;
        }
    }

    private enum SqlTokenKind
    {
        Word,
        Placeholder,
        StringLiteral,
        NumericLiteral,
        BacktickIdentifier,
        Semicolon,
        Symbol
    }

    private sealed record SqlToken(SqlTokenKind Kind, string Text);

    /// <summary>
    /// A minimal hand-rolled tokenizer sufficient to detect statement boundaries, statement-leading keywords,
    /// placeholders, and inline literals. It is not a full SQL parser and does not need to be: the validator
    /// only needs to classify tokens, not understand SQL semantics. Internal by design — tests exercise the
    /// validator's accept/reject behavior, not this tokenizer's output.
    /// </summary>
    private static class SqlTokenizer
    {
        public static List<SqlToken> Tokenize(string sql)
        {
            var tokens = new List<SqlToken>();
            var i = 0;
            var length = sql.Length;

            while (i < length)
            {
                var c = sql[i];

                if (char.IsWhiteSpace(c))
                {
                    i++;
                    continue;
                }

                if (c == '-' && i + 1 < length && sql[i + 1] == '-')
                {
                    while (i < length && sql[i] != '\n')
                    {
                        i++;
                    }
                    continue;
                }

                if (c == '/' && i + 1 < length && sql[i + 1] == '*')
                {
                    i += 2;
                    while (i + 1 < length && !(sql[i] == '*' && sql[i + 1] == '/'))
                    {
                        i++;
                    }
                    i = Math.Min(i + 2, length);
                    continue;
                }

                if (c is '\'' or '"')
                {
                    var quote = c;
                    var start = i;
                    i++;
                    while (i < length)
                    {
                        if (sql[i] == '\\' && i + 1 < length)
                        {
                            i += 2;
                            continue;
                        }

                        if (sql[i] == quote)
                        {
                            if (i + 1 < length && sql[i + 1] == quote)
                            {
                                i += 2;
                                continue;
                            }
                            i++;
                            break;
                        }

                        i++;
                    }

                    tokens.Add(new SqlToken(SqlTokenKind.StringLiteral, sql[start..i]));
                    continue;
                }

                if (c == '`')
                {
                    var start = i;
                    i++;
                    while (i < length)
                    {
                        if (sql[i] == '`')
                        {
                            if (i + 1 < length && sql[i + 1] == '`')
                            {
                                i += 2;
                                continue;
                            }
                            i++;
                            break;
                        }
                        i++;
                    }

                    tokens.Add(new SqlToken(SqlTokenKind.BacktickIdentifier, sql[start..i]));
                    continue;
                }

                if (c == '@')
                {
                    var start = i;
                    i++;
                    while (i < length && (char.IsLetterOrDigit(sql[i]) || sql[i] == '_'))
                    {
                        i++;
                    }

                    tokens.Add(new SqlToken(SqlTokenKind.Placeholder, sql[(start + 1)..i]));
                    continue;
                }

                if (char.IsDigit(c))
                {
                    var start = i;
                    while (i < length && char.IsDigit(sql[i]))
                    {
                        i++;
                    }
                    if (i < length && sql[i] == '.' && i + 1 < length && char.IsDigit(sql[i + 1]))
                    {
                        i++;
                        while (i < length && char.IsDigit(sql[i]))
                        {
                            i++;
                        }
                    }

                    tokens.Add(new SqlToken(SqlTokenKind.NumericLiteral, sql[start..i]));
                    continue;
                }

                if (char.IsLetter(c) || c == '_')
                {
                    var start = i;
                    while (i < length && (char.IsLetterOrDigit(sql[i]) || sql[i] == '_'))
                    {
                        i++;
                    }

                    tokens.Add(new SqlToken(SqlTokenKind.Word, sql[start..i]));
                    continue;
                }

                if (c == ';')
                {
                    tokens.Add(new SqlToken(SqlTokenKind.Semicolon, ";"));
                    i++;
                    continue;
                }

                tokens.Add(new SqlToken(SqlTokenKind.Symbol, c.ToString()));
                i++;
            }

            return tokens;
        }
    }
}

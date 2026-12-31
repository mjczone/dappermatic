using System.Data;
using System.Data.Common;
using System.Text.RegularExpressions;
using MJCZone.DapperMatic.Models;

namespace MJCZone.DapperMatic.Providers.SqlServer;

public partial class SqlServerMethods
{
    /// <inheritdoc/>
    public override async Task<List<DmProviderTrigger>> GetTriggersAsync(
        IDbConnection db,
        string? schemaName,
        string tableName,
        string? triggerNameFilter = null,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        var (sql, parameters) = SqlGetTriggers(schemaName, tableName, triggerNameFilter);
        var rows = await QueryAsync<SqlServerTriggerRow>(
                db,
                sql,
                parameters,
                tx: tx,
                cancellationToken: cancellationToken
            )
            .ConfigureAwait(false);
        return [.. rows.Select(ReadTrigger)];
    }

    /// <inheritdoc/>
    /// <remarks>SQL Server knows the columns that a trigger uses, but gives an error for a trigger that is already broken.</remarks>
    protected override async Task<List<string>> GetTriggerColumnsAsync(
        IDbConnection db,
        string? schemaName,
        string tableName,
        DmProviderTrigger stored,
        IReadOnlyCollection<string> columnNames,
        IDbTransaction? tx,
        CancellationToken cancellationToken
    )
    {
        ArgumentNullException.ThrowIfNull(stored);
        ArgumentNullException.ThrowIfNull(columnNames);
        try
        {
            var (sql, parameters) = SqlGetTriggerColumns(schemaName, stored.Name);
            var used = await QueryAsync<string>(db, sql, parameters, tx: tx, cancellationToken: cancellationToken)
                .ConfigureAwait(false);
            return [.. columnNames.Where(c => used.Contains(c, StringComparer.OrdinalIgnoreCase))];
        }
        catch (DbException ex) when (!DmDatabaseErrors.IsDeadlock(ex))
        {
            return [.. columnNames.Where(c => SqlExpressionText.Mentions(stored.Body, c))];
        }
    }

    private static DmSqlServerTrigger ReadTrigger(SqlServerTriggerRow row)
    {
        var body = row.Definition is null ? null : ReadTriggerBody(row.Definition);
        var events = row
            .Events.Split(',')
            .Select(e => Enum.Parse<DmSqlServerTriggerEvents>(e, ignoreCase: true))
            .Aggregate(DmSqlServerTriggerEvents.None, (all, e) => all | e);
        return new DmSqlServerTrigger(
            row.Name,
            row.IsInsteadOf ? DmSqlServerTriggerTiming.InsteadOf : DmSqlServerTriggerTiming.After,
            events,
            body,
            row.ExecuteAs,
            row.IsNotForReplication,
            !row.IsDisabled
        )
        {
            OtherFeatures =
                body is null ? "its text, which is encrypted"
                : row.HasOrder ? "its place as the first or last trigger, which sp_settriggerorder sets"
                : null,
        };
    }

    /// <summary>
    /// Finds the body in the statement that created a trigger: what comes after the <c>AS</c> that ends the header.
    /// </summary>
    private static string? ReadTriggerBody(string definition)
    {
        var previous = string.Empty;
        foreach (Match token in TriggerTokenRegex().Matches(definition))
        {
            if (
                token.Value.Equals("AS", StringComparison.OrdinalIgnoreCase)
                && !previous.Equals("EXECUTE", StringComparison.OrdinalIgnoreCase)
                && !previous.Equals("EXEC", StringComparison.OrdinalIgnoreCase)
            )
            {
                return definition[(token.Index + token.Length)..];
            }

            if (!token.Value.StartsWith("--", StringComparison.Ordinal) && !token.Value.StartsWith("/*", StringComparison.Ordinal))
            {
                previous = token.Value;
            }
        }

        return null;
    }

    // A comment, a name or text in quotes, a word, or any other character
    [GeneratedRegex(
        """--[^\n]*|/\*.*?\*/|'(?:[^']|'')*'|\[(?:[^\]]|\]\])*\]|"(?:[^"]|"")*"|\w+|\S""",
        RegexOptions.Singleline | RegexOptions.CultureInvariant
    )]
    private static partial Regex TriggerTokenRegex();
}

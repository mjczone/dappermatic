using System.Data;
using MJCZone.DapperMatic.Models;

namespace MJCZone.DapperMatic.Providers.Sqlite;

public partial class SqliteMethods
{
    /// <inheritdoc/>
    protected override bool TriggersFollowColumnRenames => true;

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
        var rows = await QueryAsync<(string Name, string Sql)>(
                db,
                sql,
                parameters,
                tx: tx,
                cancellationToken: cancellationToken
            )
            .ConfigureAwait(false);
        return [.. rows.Select(r => ReadTrigger(r.Name, r.Sql))];
    }

    /// <summary>
    /// Reads a trigger from the statement that created it, which SQLite keeps as it was written.
    /// </summary>
    private static DmSqliteTrigger ReadTrigger(string name, string sql)
    {
        var tokens = SqliteToken.Split(sql);
        var begin = tokens.FindIndex(t => t.Is("BEGIN"));
        var end = tokens.FindLastIndex(t => t.Is("END"));
        var header = tokens[..begin];
        var on = header.FindIndex(t => t.Is("ON"));
        var action = header.FindIndex(t => t.Is("INSERT") || t.Is("UPDATE") || t.Is("DELETE"));
        var when = header.FindIndex(on, t => t.Is("WHEN"));
        var condition = when < 0 ? null : sql[tokens[when + 1].Start..tokens[begin - 1].End];
        return new DmSqliteTrigger(
            name,
            header[..action].Exists(t => t.Is("AFTER")) ? DmSqliteTriggerTiming.After : DmSqliteTriggerTiming.Before,
            Enum.Parse<DmSqliteTriggerEvent>(header[action].Text, ignoreCase: true),
            sql[tokens[begin].End..tokens[end].Start],
            condition is null ? null : WithoutOuterParentheses(condition),
            header[(action + 1)..on].Where(t => !t.Is("OF") && t.Text != ",").Select(t => t.Name)
        );
    }

    // Only those that DapperMatic writes itself, so that a declared condition stays as it is
    private static string WithoutOuterParentheses(string condition) =>
        SqliteToken.Split(condition) is [var only] && only.IsGroup ? condition[1..^1].Trim() : condition;
}

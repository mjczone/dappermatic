using System.Data;
using System.Data.Common;
using System.Text.RegularExpressions;
using MJCZone.DapperMatic.Models;

namespace MJCZone.DapperMatic.Providers.MySql;

public partial class MySqlMethods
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
        var rows = await QueryAsync<(string Name, string Timing, string Events)>(
                db,
                sql,
                parameters,
                tx: tx,
                cancellationToken: cancellationToken
            )
            .ConfigureAwait(false);
        var triggers = new List<DmProviderTrigger>();
        for (var i = 0; i < rows.Count; i++)
        {
            var (name, timing, events) = rows[i];
            var (_, sqlMode, statement) = (
                await QueryAsync<(string Name, string SqlMode, string Statement)>(
                        db,
                        SqlShowCreateTrigger(name),
                        tx: tx,
                        cancellationToken: cancellationToken
                    )
                    .ConfigureAwait(false)
            )
                .Single();
            var header = TriggerHeaderRegex().Match(statement);
            var next = i + 1 < rows.Count && rows[i + 1].Timing == timing && rows[i + 1].Events == events ? rows[i + 1].Name : null;
            triggers.Add(
                new DmMySqlTrigger(
                    name,
                    Enum.Parse<DmMySqlTriggerTiming>(timing, ignoreCase: true),
                    Enum.Parse<DmMySqlTriggerEvents>(events, ignoreCase: true),
                    statement[header.Length..],
                    ReadUpdatedColumns(header.Value)
                )
                {
                    StoredStatement = statement,
                    StoredDefiner = ReadDefiner(statement),
                    StoredSqlMode = sqlMode,
                    NextTriggerName = next,
                }
            );
        }

        return triggers;
    }

    /// <inheritdoc/>
    public override async Task<bool> CreateTriggerIfNotExistsAsync(
        IDbConnection db,
        string? schemaName,
        string tableName,
        DmProviderTrigger trigger,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        await RequireTriggerSupportAsync(db, [trigger], tx, cancellationToken).ConfigureAwait(false);
        return await base.CreateTriggerIfNotExistsAsync(db, schemaName, tableName, trigger, tx, cancellationToken)
            .ConfigureAwait(false);
    }

    /// <inheritdoc/>
    public override async Task<bool> AlterTriggerIfExistsAsync(
        IDbConnection db,
        string? schemaName,
        string tableName,
        DmProviderTrigger trigger,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        await RequireTriggerSupportAsync(db, [trigger], tx, cancellationToken).ConfigureAwait(false);
        return await KeepTriggersAsync(
                db,
                schemaName,
                tableName,
                [trigger.Name],
                () => base.AlterTriggerIfExistsAsync(db, schemaName, tableName, trigger, tx, cancellationToken),
                tx,
                cancellationToken
            )
            .ConfigureAwait(false);
    }

    /// <inheritdoc/>
    public override async Task<bool> RenameTriggerIfExistsAsync(
        IDbConnection db,
        string? schemaName,
        string tableName,
        string triggerName,
        string newTriggerName,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        var stored = await GetTriggerAsync(db, schemaName, tableName, triggerName, tx, cancellationToken).ConfigureAwait(false);
        return await KeepTriggersAsync(
                db,
                schemaName,
                tableName,
                [triggerName],
                () =>
                    InSqlModeAsync(
                        db,
                        (stored as DmMySqlTrigger)?.StoredSqlMode,
                        () => base.RenameTriggerIfExistsAsync(db, schemaName, tableName, triggerName, newTriggerName, tx, cancellationToken),
                        tx,
                        cancellationToken
                    ),
                tx,
                cancellationToken
            )
            .ConfigureAwait(false);
    }

    /// <inheritdoc/>
    /// <remarks>
    /// MySQL changes a column that a trigger uses, so the trigger can stay. That matters, because MySQL would not bring a dropped one
    /// back when the run fails. Until the model's triggers are applied, a trigger that uses the column refuses changes to the rows.
    /// </remarks>
    protected override Task<IReadOnlyList<(DmTable Table, DmProviderElementChange Change)>> ReleaseTriggersAsync(
        IDbConnection db,
        DmTable table,
        string existingTableName,
        IReadOnlyCollection<string> columnNames,
        bool applyDrops,
        IDbTransaction? tx,
        CancellationToken cancellationToken
    )
    {
        ArgumentNullException.ThrowIfNull(table);
        ArgumentNullException.ThrowIfNull(columnNames);
        var gone = columnNames.Where(c => !table.Columns.Exists(own => NormalizeName(own.ColumnName).Equals(c, StringComparison.OrdinalIgnoreCase)));
        foreach (var trigger in table.ProviderElements.OfType<DmMySqlTrigger>())
        {
            if (gone.FirstOrDefault(c => trigger.UpdateOf.Contains(c, StringComparer.OrdinalIgnoreCase) || UsesRowColumn(trigger.Body, c)) is { } column)
            {
                throw new InvalidOperationException(
                    $"Trigger '{trigger.Name}' of table '{table.TableName}' uses column '{column}', which the model no longer has."
                );
            }
        }

        return Task.FromResult<IReadOnlyList<(DmTable Table, DmProviderElementChange Change)>>([]);
    }

    /// <inheritdoc/>
    protected override void NoteTriggerMove(IReadOnlyList<DmProviderTrigger> stored, DmProviderTrigger moved, string? newName)
    {
        ArgumentNullException.ThrowIfNull(stored);
        ArgumentNullException.ThrowIfNull(moved);
        foreach (var trigger in stored.OfType<DmMySqlTrigger>().Where(t => t.NextTriggerName == moved.Name))
        {
            trigger.NextTriggerName = newName ?? ((DmMySqlTrigger)moved).NextTriggerName;
        }
    }

    /// <summary>
    /// Determines whether a body is a block already.
    /// </summary>
    private static bool IsTriggerBlock(string body) => TriggerBlockRegex().IsMatch(body);

    private static List<string> ReadUpdatedColumns(string header) =>
        UpdatedColumnsRegex().Match(header) is { Success: true } match
            ? [.. match.Groups[1].Value.Split(',').Select(c => c.Trim().Trim('`'))]
            : [];

    /// <summary>
    /// Changes the triggers of a table, and creates one that was dropped again when its replacement is refused. MySQL cannot roll
    /// that back.
    /// </summary>
    private async Task<TResult> KeepTriggersAsync<TResult>(
        IDbConnection db,
        string? schemaName,
        string tableName,
        IReadOnlyCollection<string> changedTriggers,
        Func<Task<TResult>> change,
        IDbTransaction? tx,
        CancellationToken cancellationToken
    )
    {
        var before = await GetTriggersAsync(db, schemaName, tableName, null, tx, cancellationToken).ConfigureAwait(false);
        var definers = before
            .Where(t => changedTriggers.Contains(t.Name, StringComparer.OrdinalIgnoreCase))
            .Select(t => ((DmMySqlTrigger)t).StoredDefiner);
        await RequireDefinersAsync(db, tableName, definers, tx, cancellationToken).ConfigureAwait(false);
        try
        {
            return await change().ConfigureAwait(false);
        }
        catch (DbException ex)
        {
            try
            {
                await RestoreTriggersAsync(db, schemaName, tableName, [.. before.Cast<DmMySqlTrigger>()], tx, cancellationToken)
                    .ConfigureAwait(false);
            }
            catch (DbException restoreError)
            {
                throw new InvalidOperationException(
                    $"A trigger of table '{tableName}' could not be changed ({ex.Message}), and the triggers that the table had could "
                        + $"not be created again: {restoreError.Message}",
                    ex
                );
            }

            throw;
        }
    }

    /// <summary>
    /// Makes sure that the user can create triggers for the accounts that the changed ones belong to. MySQL has to drop a trigger to
    /// change it, and without that permission, neither the new trigger nor the old one could be created.
    /// </summary>
    private async Task RequireDefinersAsync(
        IDbConnection db,
        string tableName,
        IEnumerable<string?> definers,
        IDbTransaction? tx,
        CancellationToken cancellationToken
    )
    {
        var current = await ExecuteScalarAsync<string>(db, SqlGetCurrentUser(), tx: tx, cancellationToken: cancellationToken)
            .ConfigureAwait(false);
        foreach (var definer in definers.OfType<string>().Distinct().Where(d => d.Replace("`", string.Empty, StringComparison.Ordinal) != current))
        {
            var name = $"dm_{Guid.NewGuid():N}";
            await ExecuteAsync(db, SqlCreateEmptyTrigger(name, tableName, definer), tx: tx, cancellationToken: cancellationToken)
                .ConfigureAwait(false);
            await ExecuteTogetherAsync(db, [$"DROP TRIGGER {QuoteName(name)}"], tx, cancellationToken).ConfigureAwait(false);
        }
    }

    /// <summary>
    /// Gives a table the triggers that it had, in the same order.
    /// </summary>
    private async Task RestoreTriggersAsync(
        IDbConnection db,
        string? schemaName,
        string tableName,
        IReadOnlyList<DmMySqlTrigger> before,
        IDbTransaction? tx,
        CancellationToken cancellationToken
    )
    {
        var after = await GetTriggersAsync(db, schemaName, tableName, null, tx, cancellationToken).ConfigureAwait(false);
        bool IsUnchanged(DmMySqlTrigger trigger) =>
            after.Exists(t => t.Name == trigger.Name && ((DmMySqlTrigger)t).StoredStatement == trigger.StoredStatement);
        foreach (var trigger in after.Where(t => !before.Any(b => b.Name == t.Name && IsUnchanged(b))))
        {
            await ExecuteTogetherAsync(db, SqlDropTrigger(schemaName, tableName, trigger), tx, cancellationToken).ConfigureAwait(false);
        }

        // Each one names the trigger after it, which has to exist by then
        foreach (var trigger in before.Where(t => !IsUnchanged(t)).Reverse())
        {
            var header = TriggerHeaderRegex().Match(trigger.StoredStatement!).Length;
            var place = trigger.NextTriggerName is null ? string.Empty : $"PRECEDES {QuoteStoredName(trigger.NextTriggerName)} ";
            await InSqlModeAsync(
                    db,
                    trigger.StoredSqlMode,
                    () =>
                        ExecuteAsync(
                            db,
                            trigger.StoredStatement!.Insert(header, place),
                            tx: tx,
                            cancellationToken: cancellationToken
                        ),
                    tx,
                    cancellationToken
                )
                .ConfigureAwait(false);
        }
    }

    /// <summary>
    /// Refuses triggers that only MariaDB 12.0 and later have. The error of the others only points at the syntax.
    /// </summary>
    private async Task RequireTriggerSupportAsync(
        IDbConnection db,
        IEnumerable<DmProviderTrigger> triggers,
        IDbTransaction? tx,
        CancellationToken cancellationToken
    )
    {
        var special = triggers
            .OfType<DmMySqlTrigger>()
            .FirstOrDefault(t => t.UpdateOf.Count > 0 || !Enum.IsDefined(t.Events));
        if (special is null)
        {
            return;
        }

        var (isMariaDb, _, version) = await GetServerAsync(db, tx, cancellationToken).ConfigureAwait(false);
        if (!isMariaDb || version.Major < 12)
        {
            throw new NotSupportedException(
                $"Trigger '{special.Name}' has more than one event, or columns for UPDATE. Only MariaDB 12.0 and later support that. "
                    + "Declare a trigger for each event."
            );
        }
    }

    /// <summary>
    /// Reads the account from the statement that created a trigger or a function. In the ANSI_QUOTES mode, it is in double quotes.
    /// </summary>
    private static string? ReadDefiner(string statement) =>
        DefinerRegex().Match(statement) is { Success: true } match
            ? string.Join(
                '@',
                match
                    .Groups[1]
                    .Captures.Select(c => c.Value)
                    .Select(c =>
                        c[0] == '"' ? $"`{c[1..^1].Replace("\"\"", "\"", StringComparison.Ordinal).Replace("`", "``", StringComparison.Ordinal)}`" : c
                    )
            )
            : null;

    /// <summary>
    /// Runs statements with stored text in the SQL mode that the text was written in. The mode decides what quotes and backslashes mean.
    /// </summary>
    private async Task<TResult> InSqlModeAsync<TResult>(
        IDbConnection db,
        string? sqlMode,
        Func<Task<TResult>> work,
        IDbTransaction? tx,
        CancellationToken cancellationToken
    )
    {
        // The mode belongs to the session, so the connection must not be closed and opened in between
        var opened = db.State != ConnectionState.Open;
        if (opened)
        {
            db.Open();
        }

        try
        {
            var current = await ExecuteScalarAsync<string>(db, SqlGetSqlMode(), tx: tx, cancellationToken: cancellationToken)
                .ConfigureAwait(false);
            if (sqlMode is null || sqlMode == current)
            {
                return await work().ConfigureAwait(false);
            }

            await ExecuteAsync(db, SqlSetSqlMode(sqlMode), tx: tx, cancellationToken: cancellationToken).ConfigureAwait(false);
            try
            {
                return await work().ConfigureAwait(false);
            }
            finally
            {
                await ExecuteAsync(db, SqlSetSqlMode(current ?? string.Empty), tx: tx, cancellationToken: CancellationToken.None)
                    .ConfigureAwait(false);
            }
        }
        finally
        {
            if (opened)
            {
                db.Close();
            }
        }
    }

    [GeneratedRegex(
        """^CREATE\s+(?:OR\s+REPLACE\s+)?DEFINER\s*=\s*(`(?:[^`]|``)*`|"(?:[^"]|"")*")(?:@(?<1>`(?:[^`]|``)*`|"(?:[^"]|"")*"))?""",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant
    )]
    private static partial Regex DefinerRegex();

    // Everything before the body. Names in backquotes can have any text.
    [GeneratedRegex(
        @"^(?:`(?:[^`]|``)*`|[^`])*?\bFOR\s+EACH\s+ROW\b\s*",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant
    )]
    private static partial Regex TriggerHeaderRegex();

    [GeneratedRegex(
        @"\bUPDATE\s+OF\s+((?:`[^`]+`|\w+)(?:\s*,\s*(?:`[^`]+`|\w+))*)\s+(?:OR|ON)\b",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant
    )]
    private static partial Regex UpdatedColumnsRegex();

    [GeneratedRegex(@"^BEGIN\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex TriggerBlockRegex();
}

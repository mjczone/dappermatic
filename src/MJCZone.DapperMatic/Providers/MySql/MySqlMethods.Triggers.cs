using System.Data;
using System.Data.Common;
using System.Text.RegularExpressions;
using MJCZone.DapperMatic.Models;
using MJCZone.DapperMatic.Providers.Base;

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
        if (rows.Count == 0)
        {
            return [];
        }

        var sessionMode = await ExecuteScalarAsync<string>(db, SqlGetSqlMode(), tx: tx, cancellationToken: cancellationToken)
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
                    SessionSqlMode = sessionMode,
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
        return await KeepTriggersAsync(
                db,
                schemaName,
                tableName,
                [triggerName],
                () => base.RenameTriggerIfExistsAsync(db, schemaName, tableName, triggerName, newTriggerName, tx, cancellationToken),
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

    /// <inheritdoc/>
    /// <remarks>MySQL refuses to place a trigger before one that is for another event.</remarks>
    protected override void NoteTriggerChange(
        IReadOnlyList<DmProviderTrigger> stored,
        DmProviderTrigger changed,
        DmProviderTrigger declared
    )
    {
        ArgumentNullException.ThrowIfNull(stored);
        var (before, after) = ((DmMySqlTrigger)changed, (DmMySqlTrigger)declared);
        if (before.Timing == after.Timing && before.Events == after.Events)
        {
            return;
        }

        // When it is renamed too, the others name it by its new name already
        var names = new[] { before.Name, NormalizeName(after.Name) };
        foreach (var trigger in stored.OfType<DmMySqlTrigger>().Where(t => names.Contains(t.NextTriggerName)))
        {
            trigger.NextTriggerName = before.NextTriggerName;
        }
    }

    /// <inheritdoc/>
    protected override async Task<bool> IsTriggerBrokenAsync(
        IDbConnection db,
        string? schemaName,
        string tableName,
        DmProviderTrigger stored,
        IDbTransaction? tx,
        CancellationToken cancellationToken
    )
    {
        ArgumentNullException.ThrowIfNull(stored);
        List<string> used = [.. ReadRowColumns(stored.Body!), .. ((DmMySqlTrigger)stored).UpdateOf];
        if (used.Count == 0)
        {
            return false;
        }

        var columns = await GetColumnNamesAsync(db, schemaName, tableName, null, tx, cancellationToken).ConfigureAwait(false);
        return used.Exists(c => !columns.Contains(c, StringComparer.OrdinalIgnoreCase));
    }

    /// <summary>
    /// Finds the columns that a body uses as <c>NEW.name</c> or <c>OLD.name</c>.
    /// </summary>
    private static List<string> ReadRowColumns(string body)
    {
        var tokens = SqlFunctionText.Tokenize(body, hasBackslashes: true);
        var columns = new List<string>();
        for (var i = 0; i + 2 < tokens.Count; i++)
        {
            if (tokens[i].Value.ToUpperInvariant() is "NEW" or "OLD" && tokens[i + 1].Value == ".")
            {
                var name = tokens[i + 2].Value;
                columns.Add(
                    name[0] == '`' ? name[1..^1].Replace("``", "`", StringComparison.Ordinal)
                    : name[0] == '"' ? name[1..^1].Replace("\"\"", "\"", StringComparison.Ordinal)
                    : name
                );
            }
        }

        return columns;
    }

    /// <summary>
    /// Determines whether SQL uses a user variable, such as <c>@total</c>. System variables start with <c>@@</c>.
    /// </summary>
    private static bool UsesUserVariables(string sql)
    {
        var tokens = SqlFunctionText.Tokenize(sql, hasBackslashes: true);
        bool IsSign(int i) => i >= 0 && i < tokens.Count && tokens[i].Value == "@";

        // An account has one too, after a name in quotes
        return Enumerable
            .Range(0, tokens.Count)
            .Any(i => IsSign(i) && !IsSign(i - 1) && !IsSign(i + 1) && (i == 0 || !"`'\"".Contains(tokens[i - 1].Value[0], StringComparison.Ordinal)));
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
        // The SQL mode belongs to the session, so the connection must not be closed and opened in between
        var opened = db.State != ConnectionState.Open;
        if (opened)
        {
            db.Open();
        }

        try
        {
            List<DmMySqlTrigger> before =
            [
                .. (await GetTriggersAsync(db, schemaName, tableName, null, tx, cancellationToken).ConfigureAwait(false)).Cast<DmMySqlTrigger>(),
            ];
            var changed = before.Where(t => changedTriggers.Contains(t.Name, StringComparer.OrdinalIgnoreCase)).ToList();
            RequireUserVariables(db, changed);
            await RequireDefinersAsync(db, tableName, changed.Select(t => t.StoredDefiner), tx, cancellationToken).ConfigureAwait(false);
            var database = db.Database;
            try
            {
                return await change().ConfigureAwait(false);
            }
            catch (Exception ex)
            {
                await RestoreTriggersAsync(db, database, schemaName, tableName, before, ex, tx).ConfigureAwait(false);
                throw;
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

    /// <summary>
    /// Makes sure that the driver sends the text of the triggers. It refuses user variables unless the connection allows them, and
    /// a trigger that is dropped by then could not be created again.
    /// </summary>
    private static void RequireUserVariables(IDbConnection db, IEnumerable<DmMySqlTrigger> triggers)
    {
        if (
            triggers.FirstOrDefault(t => UsesUserVariables(t.StoredStatement!)) is { } trigger
            && !IsOn(db.ConnectionString, "AllowUserVariables", otherwise: false)
        )
        {
            throw new InvalidOperationException(
                $"Trigger '{trigger.Name}' uses a user variable, which both MySQL drivers refuse unless the connection string has "
                    + "AllowUserVariables=True. Without it, the trigger could not be created again."
            );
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
    /// <exception cref="InvalidOperationException">A trigger could not be created again. The message has its text.</exception>
    private async Task RestoreTriggersAsync(
        IDbConnection db,
        string database,
        string? schemaName,
        string tableName,
        List<DmMySqlTrigger> before,
        Exception cause,
        IDbTransaction? tx
    )
    {
        List<DmMySqlTrigger> missing = [.. before];
        Exception? error = null;
        try
        {
            if (db.State != ConnectionState.Open)
            {
                // MySqlConnector closes the connection when MariaDB gives an error whose number means a lost connection on MySQL
                tx = null;
                db.Close();
                db.Open();
                if (db.Database != database)
                {
                    db.ChangeDatabase(database);
                }
            }
            else if (before.Count > 0)
            {
                // The change can have stopped before it put the mode back
                await ExecuteAsync(db, SqlSetSqlMode(before[0].SessionSqlMode!), tx: tx, cancellationToken: CancellationToken.None)
                    .ConfigureAwait(false);
            }

            var after = await GetTriggersAsync(db, schemaName, tableName, null, tx, CancellationToken.None).ConfigureAwait(false);
            bool IsUnchanged(DmMySqlTrigger trigger) =>
                after.Exists(t => t.Name == trigger.Name && ((DmMySqlTrigger)t).StoredStatement == trigger.StoredStatement);
            missing.RemoveAll(IsUnchanged);
            foreach (var trigger in after.Where(t => !before.Exists(b => b.Name == t.Name && IsUnchanged(b))))
            {
                await ExecuteTogetherAsync(db, SqlDropTrigger(schemaName, tableName, trigger), tx, CancellationToken.None)
                    .ConfigureAwait(false);
            }
        }
        catch (Exception ex)
        {
            error = ex;
        }

        // Each one names the trigger after it, which has to exist by then
        foreach (var trigger in error is null ? Enumerable.Reverse(missing).ToList() : [])
        {
            var next = trigger.NextTriggerName;
            while (missing.Find(t => t != trigger && t.Name == next) is { } absent)
            {
                next = absent.NextTriggerName;
            }

            var header = TriggerHeaderRegex().Match(trigger.StoredStatement!).Length;
            var place = next is null ? string.Empty : $"PRECEDES {QuoteStoredName(next)} ";
            try
            {
                await InSqlModeAsync(
                        db,
                        trigger.StoredSqlMode,
                        () => ExecuteAsync(db, trigger.StoredStatement!.Insert(header, place), tx: tx, cancellationToken: CancellationToken.None),
                        tx,
                        CancellationToken.None
                    )
                    .ConfigureAwait(false);
                missing.Remove(trigger);
            }
            catch (Exception ex) when (ex is DbException or InvalidOperationException)
            {
                error = ex;
            }
        }

        if (error is not null)
        {
            throw new InvalidOperationException(
                $"A trigger of table '{tableName}' could not be changed ({cause.Message}), and not every trigger that the table had could "
                    + $"be created again: {error.Message} Check these triggers, and create those that are missing:\n"
                    + string.Join(";\n", missing.Select(t => t.StoredStatement)),
                cause
            );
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

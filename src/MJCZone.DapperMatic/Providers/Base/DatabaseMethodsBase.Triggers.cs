using System.Data;
using System.Text.RegularExpressions;
using MJCZone.DapperMatic.Models;

namespace MJCZone.DapperMatic.Providers.Base;

public abstract partial class DatabaseMethodsBase
{
    /// <summary>
    /// Gets a value indicating whether the database renames a column in the triggers that use it too.
    /// </summary>
    protected virtual bool TriggersFollowColumnRenames => false;

    /// <inheritdoc/>
    public virtual async Task<bool> DoesTriggerExistAsync(
        IDbConnection db,
        string? schemaName,
        string tableName,
        string triggerName,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    ) =>
        await GetTriggerAsync(db, schemaName, tableName, triggerName, tx, cancellationToken).ConfigureAwait(false)
            is not null;

    /// <inheritdoc/>
    public virtual async Task<DmProviderTrigger?> GetTriggerAsync(
        IDbConnection db,
        string? schemaName,
        string tableName,
        string triggerName,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(triggerName);
        return FindTrigger(
            await GetTriggersAsync(db, schemaName, tableName, null, tx, cancellationToken).ConfigureAwait(false),
            triggerName
        );
    }

    /// <inheritdoc/>
    public virtual Task<List<DmProviderTrigger>> GetTriggersAsync(
        IDbConnection db,
        string? schemaName,
        string tableName,
        string? triggerNameFilter = null,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    ) => Task.FromResult<List<DmProviderTrigger>>([]);

    /// <inheritdoc/>
    public virtual async Task<List<string>> GetTriggerNamesAsync(
        IDbConnection db,
        string? schemaName,
        string tableName,
        string? triggerNameFilter = null,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    ) =>
        [
            .. (
                await GetTriggersAsync(db, schemaName, tableName, triggerNameFilter, tx, cancellationToken)
                    .ConfigureAwait(false)
            ).Select(t => t.Name),
        ];

    /// <inheritdoc/>
    public virtual async Task<bool> CreateTriggerIfNotExistsAsync(
        IDbConnection db,
        string? schemaName,
        string tableName,
        DmProviderTrigger trigger,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        RequireOwnTrigger(trigger, tableName);
        if (
            await DoesTriggerExistAsync(db, schemaName, tableName, trigger.Name, tx, cancellationToken)
                .ConfigureAwait(false)
        )
        {
            return false;
        }

        await ExecuteTogetherAsync(db, SqlCreateTrigger(schemaName, tableName, trigger), tx, cancellationToken)
            .ConfigureAwait(false);
        return true;
    }

    /// <inheritdoc/>
    public virtual async Task<bool> AlterTriggerIfExistsAsync(
        IDbConnection db,
        string? schemaName,
        string tableName,
        DmProviderTrigger trigger,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        RequireOwnTrigger(trigger, tableName);
        if (
            await GetTriggerAsync(db, schemaName, tableName, trigger.Name, tx, cancellationToken).ConfigureAwait(false)
            is not { } stored
        )
        {
            return false;
        }

        if (stored.OtherFeatures is { } features)
        {
            throw new InvalidOperationException($"Trigger '{stored.Name}' cannot be changed, because that would lose {features}.");
        }

        await ExecuteTogetherAsync(
                db,
                SqlChangeTrigger(schemaName, tableName, stored, trigger.WithName(stored.Name)),
                tx,
                cancellationToken
            )
            .ConfigureAwait(false);
        return true;
    }

    /// <inheritdoc/>
    public virtual async Task<bool> RenameTriggerIfExistsAsync(
        IDbConnection db,
        string? schemaName,
        string tableName,
        string triggerName,
        string newTriggerName,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(newTriggerName);
        RequireSupportedName("trigger", newTriggerName, tableName);
        if (
            await GetTriggerAsync(db, schemaName, tableName, triggerName, tx, cancellationToken).ConfigureAwait(false)
            is not { } stored
        )
        {
            return false;
        }

        await ExecuteTogetherAsync(
                db,
                SqlRenameTrigger(schemaName, tableName, stored, newTriggerName),
                tx,
                cancellationToken
            )
            .ConfigureAwait(false);
        return true;
    }

    /// <inheritdoc/>
    public virtual async Task<bool> DropTriggerIfExistsAsync(
        IDbConnection db,
        string? schemaName,
        string tableName,
        string triggerName,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        if (
            await GetTriggerAsync(db, schemaName, tableName, triggerName, tx, cancellationToken).ConfigureAwait(false)
            is not { } stored
        )
        {
            return false;
        }

        await ExecuteTogetherAsync(db, SqlDropTrigger(schemaName, tableName, stored), tx, cancellationToken)
            .ConfigureAwait(false);
        return true;
    }

    /// <summary>
    /// Reads the triggers of tables into <see cref="DmTable.ProviderElements"/>.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="schemaName">The schema of the tables.</param>
    /// <param name="tables">The tables, as they were read.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>A task that represents the asynchronous operation.</returns>
    protected async Task ReadTriggersAsync(
        IDbConnection db,
        string? schemaName,
        IReadOnlyList<DmTable> tables,
        IDbTransaction? tx,
        CancellationToken cancellationToken
    )
    {
        ArgumentNullException.ThrowIfNull(tables);
        if (tables.Count == 0)
        {
            return;
        }

        var (sql, parameters) = SqlGetTablesWithTriggers(schemaName);
        var names = await QueryAsync<string>(db, sql, parameters, tx: tx, cancellationToken: cancellationToken)
            .ConfigureAwait(false);
        foreach (var table in tables.Where(t => names.Contains(t.TableName, StringComparer.OrdinalIgnoreCase)))
        {
            table.ProviderElements.AddRange(
                await GetTriggersAsync(db, schemaName, table.TableName, null, tx, cancellationToken)
                    .ConfigureAwait(false)
            );
        }
    }

    /// <summary>
    /// Compares the triggers of a model with the database, and adds what follows to the plan.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="table">The model.</param>
    /// <param name="existingTableName">The name the table has in the database now.</param>
    /// <param name="applyChanges">Whether to plan changes to triggers that differ. Otherwise they are drift.</param>
    /// <param name="applyDrops">Whether to plan the drops the model declares. Otherwise they are drift.</param>
    /// <param name="changes">The changes of the plan.</param>
    /// <param name="statements">The statements that make the changes.</param>
    /// <param name="drift">The differences that the plan leaves.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>A task that represents the asynchronous operation.</returns>
    protected async Task PlanTriggersAsync(
        IDbConnection db,
        DmTable table,
        string existingTableName,
        bool applyChanges,
        bool applyDrops,
        List<DmProviderElementChange> changes,
        List<string> statements,
        List<DmSchemaDrift> drift,
        IDbTransaction? tx,
        CancellationToken cancellationToken
    )
    {
        ArgumentNullException.ThrowIfNull(table);
        ArgumentNullException.ThrowIfNull(changes);
        ArgumentNullException.ThrowIfNull(statements);
        ArgumentNullException.ThrowIfNull(drift);

        var schema = table.SchemaName;
        var (declaredTriggers, dropped) = GetOwnTriggers(table);
        CheckTriggerNames(table, declaredTriggers, dropped);
        var stored = await GetTriggersAsync(db, schema, existingTableName, null, tx, cancellationToken)
            .ConfigureAwait(false);

        List<DmProviderTrigger> all = [.. stored];
        foreach (var trigger in stored.Where(t => dropped.Exists(d => IsTriggerNamed(t, d))).ToList())
        {
            stored.Remove(trigger);
            if (applyDrops)
            {
                NoteTriggerMove(all, trigger, null);
                changes.Add(TriggerChange(trigger.Name, DmProviderElementChangeType.Dropped));
                statements.AddRange(SqlDropTrigger(schema, existingTableName, trigger));
            }
            else
            {
                drift.Add(TriggerDrift(trigger, null, "is declared as dropped but still exists"));
            }
        }

        foreach (var declared in declaredTriggers)
        {
            RequireOwnTrigger(declared, table.TableName);

            // A declared rename can have it under an earlier name
            var match = declared
                .PreviousNames.Prepend(declared.Name)
                .Select(n => FindTrigger(stored, n))
                .FirstOrDefault(t => t is not null);
            if (match is null)
            {
                changes.Add(TriggerChange(declared.Name, DmProviderElementChangeType.Created));
                statements.AddRange(SqlCreateTrigger(schema, existingTableName, declared));
                continue;
            }

            stored.Remove(match);
            var isRenamed = !IsTriggerNamed(match, declared.Name);
            if (isRenamed)
            {
                NoteTriggerMove(all, match, NormalizeName(declared.Name));
                changes.Add(TriggerChange(declared.Name, DmProviderElementChangeType.Renamed, $"was '{match.Name}'"));
            }

            var difference = await CompareTriggerAsync(
                    db,
                    table,
                    existingTableName,
                    declared,
                    match,
                    tx,
                    cancellationToken
                )
                .ConfigureAwait(false);
            if (
                difference is not null
                && match.OtherFeatures is null
                && (applyChanges || await IsTriggerBrokenAsync(db, schema, existingTableName, match, tx, cancellationToken).ConfigureAwait(false))
            )
            {
                changes.Add(TriggerChange(declared.Name, DmProviderElementChangeType.Changed, difference));
                statements.AddRange(
                    SqlChangeTrigger(schema, existingTableName, match, isRenamed ? declared : declared.WithName(match.Name))
                );
                NoteTriggerChange(all, match, declared);
                continue;
            }

            if (difference is not null)
            {
                var reason = match.OtherFeatures is { } features ? $". It is not replaced, because that would lose {features}" : string.Empty;
                drift.Add(TriggerDrift(match, declared, $"differs: {difference}{reason}"));
            }

            if (isRenamed)
            {
                statements.AddRange(SqlRenameTrigger(schema, existingTableName, match, declared.Name));
            }
        }

        foreach (var trigger in stored)
        {
            drift.Add(TriggerDrift(trigger, null, "is not in the model"));
        }
    }

    /// <summary>
    /// Notes that a plan drops or renames a trigger, for databases where another trigger names it to keep its place.
    /// </summary>
    /// <param name="stored">All triggers of the table, as they were read.</param>
    /// <param name="moved">The trigger.</param>
    /// <param name="newName">Its new name, or null when it is dropped.</param>
    protected virtual void NoteTriggerMove(IReadOnlyList<DmProviderTrigger> stored, DmProviderTrigger moved, string? newName) { }

    /// <summary>
    /// Notes that a plan changes a trigger, for databases where another trigger names it to keep its place.
    /// </summary>
    /// <param name="stored">All triggers of the table, as they were read.</param>
    /// <param name="changed">The trigger, as it was read.</param>
    /// <param name="declared">The trigger, as it will be.</param>
    protected virtual void NoteTriggerChange(
        IReadOnlyList<DmProviderTrigger> stored,
        DmProviderTrigger changed,
        DmProviderTrigger declared
    ) { }

    /// <summary>
    /// Determines whether every write that runs a stored trigger fails, because the trigger uses a column that the table no longer
    /// has. Such a trigger is always changed to what the model declares.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="schemaName">The schema of the table.</param>
    /// <param name="tableName">The table, as it is named in the database.</param>
    /// <param name="stored">The trigger, as it was read.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns><c>true</c> if it is broken; otherwise, <c>false</c>.</returns>
    protected virtual Task<bool> IsTriggerBrokenAsync(
        IDbConnection db,
        string? schemaName,
        string tableName,
        DmProviderTrigger stored,
        IDbTransaction? tx,
        CancellationToken cancellationToken
    ) => Task.FromResult(false);

    /// <summary>
    /// Compares a declared trigger with the stored one.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="table">The model.</param>
    /// <param name="existingTableName">The name the table has in the database now.</param>
    /// <param name="declared">The declared trigger.</param>
    /// <param name="stored">The stored trigger.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>What differs, or null when they are equal.</returns>
    protected virtual Task<string?> CompareTriggerAsync(
        IDbConnection db,
        DmTable table,
        string existingTableName,
        DmProviderTrigger declared,
        DmProviderTrigger stored,
        IDbTransaction? tx,
        CancellationToken cancellationToken
    )
    {
        ArgumentNullException.ThrowIfNull(table);
        ArgumentNullException.ThrowIfNull(declared);
        ArgumentNullException.ThrowIfNull(stored);
        var existing = stored.GetFeatures().ToDictionary(f => f.Key, f => f.Value);
        var different = declared
            .GetFeatures()
            .Where(f =>
                (f.Value is null ? null : ReplaceSchemaPlaceholder(table.SchemaName, f.Value))
                != existing.GetValueOrDefault(f.Key)
            )
            .Select(f => f.Key)
            .ToList();
        return Task.FromResult(different.Count == 0 ? null : string.Join(", ", different));
    }

    /// <summary>
    /// Creates SQL that gets the names of the tables that have a trigger.
    /// </summary>
    /// <param name="schemaName">The schema of the tables.</param>
    /// <returns>SQL query and parameters.</returns>
    protected virtual (string sql, object parameters) SqlGetTablesWithTriggers(string? schemaName) =>
        throw new NotSupportedException($"The {ProviderType} provider does not support triggers.");

    /// <summary>
    /// Creates the SQL statements that create a trigger.
    /// </summary>
    /// <param name="schemaName">The schema of the table.</param>
    /// <param name="tableName">The name of the table.</param>
    /// <param name="trigger">The trigger.</param>
    /// <returns>The SQL statements, which run together.</returns>
    protected virtual IReadOnlyList<string> SqlCreateTrigger(string? schemaName, string tableName, DmProviderTrigger trigger) =>
        throw new NotSupportedException($"The {ProviderType} provider does not support triggers.");

    /// <summary>
    /// Creates the SQL statements that drop a trigger.
    /// </summary>
    /// <param name="schemaName">The schema of the table.</param>
    /// <param name="tableName">The name of the table.</param>
    /// <param name="stored">The trigger, as it was read.</param>
    /// <returns>The SQL statements, which run together.</returns>
    protected virtual IReadOnlyList<string> SqlDropTrigger(string? schemaName, string tableName, DmProviderTrigger stored) =>
        throw new NotSupportedException($"The {ProviderType} provider does not support triggers.");

    /// <summary>
    /// Creates the SQL statements that change a trigger, and its name if that differs too.
    /// </summary>
    /// <param name="schemaName">The schema of the table.</param>
    /// <param name="tableName">The name of the table.</param>
    /// <param name="stored">The trigger, as it was read.</param>
    /// <param name="trigger">The trigger, as it should be.</param>
    /// <returns>The SQL statements, which run together.</returns>
    protected virtual IReadOnlyList<string> SqlChangeTrigger(
        string? schemaName,
        string tableName,
        DmProviderTrigger stored,
        DmProviderTrigger trigger
    ) =>
        [
            .. SqlReleaseTrigger(schemaName, tableName, stored, tableName, trigger),
            .. SqlCreateTrigger(schemaName, tableName, trigger),
            .. SqlRestoreTrigger(schemaName, tableName, stored, trigger),
        ];

    /// <summary>
    /// Creates the SQL statements that drop a trigger that is about to be created again.
    /// </summary>
    /// <param name="schemaName">The schema of the table.</param>
    /// <param name="existingTableName">The name the table has in the database now.</param>
    /// <param name="stored">The trigger, as it was read.</param>
    /// <param name="tableName">The name the table has when the trigger is created again.</param>
    /// <param name="declared">The trigger, as it will be created.</param>
    /// <returns>The SQL statements, which run together.</returns>
    protected virtual IReadOnlyList<string> SqlReleaseTrigger(
        string? schemaName,
        string existingTableName,
        DmProviderTrigger stored,
        string tableName,
        DmProviderTrigger declared
    ) => SqlDropTrigger(schemaName, existingTableName, stored);

    /// <summary>
    /// Creates the SQL statements that give a trigger that was created again what a model does not have, such as a comment.
    /// </summary>
    /// <param name="schemaName">The schema of the table.</param>
    /// <param name="tableName">The name of the table.</param>
    /// <param name="stored">The trigger, as it was read before it was dropped.</param>
    /// <param name="declared">The trigger, as it was created.</param>
    /// <returns>The SQL statements.</returns>
    protected virtual IReadOnlyList<string> SqlRestoreTrigger(
        string? schemaName,
        string tableName,
        DmProviderTrigger stored,
        DmProviderTrigger declared
    ) => [];

    /// <summary>
    /// Creates the SQL statements that rename a trigger.
    /// </summary>
    /// <param name="schemaName">The schema of the table.</param>
    /// <param name="tableName">The name of the table.</param>
    /// <param name="stored">The trigger, as it was read.</param>
    /// <param name="newTriggerName">The new name.</param>
    /// <returns>The SQL statements, which run together.</returns>
    /// <exception cref="InvalidOperationException">The database has to create the trigger again, and that would lose something.</exception>
    protected virtual IReadOnlyList<string> SqlRenameTrigger(
        string? schemaName,
        string tableName,
        DmProviderTrigger stored,
        string newTriggerName
    )
    {
        ArgumentNullException.ThrowIfNull(stored);
        return stored.OtherFeatures is { } features
            ? throw new InvalidOperationException($"Trigger '{stored.Name}' cannot be renamed, because that would lose {features}.")
            : SqlChangeTrigger(schemaName, tableName, stored, stored.WithName(newTriggerName));
    }

    /// <summary>
    /// Drops the triggers of the model that use a column that is about to change. Applying the model's elements afterwards creates
    /// them again.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="table">The model.</param>
    /// <param name="existingTableName">The name the table has in the database now.</param>
    /// <param name="columnNames">The columns, as they are named in the database.</param>
    /// <param name="applyDrops">Whether to also drop the triggers that the model declares as dropped.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The dropped triggers, each with the model.</returns>
    protected virtual async Task<IReadOnlyList<(DmTable Table, DmProviderElementChange Change)>> ReleaseTriggersAsync(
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
        if (columnNames.Count == 0 || !HasOwnElements(table))
        {
            return [];
        }

        var stored = await GetTriggersAsync(db, table.SchemaName, existingTableName, null, tx, cancellationToken)
            .ConfigureAwait(false);
        var known = GetKnownTriggers(table, stored, applyDrops);
        var (declaredTriggers, _) = GetOwnTriggers(table);
        var released = new List<(DmTable Table, DmProviderElementChange Change)>();
        foreach (var trigger in known.Where(t => t.OtherFeatures is null))
        {
            var used = await GetTriggerColumnsAsync(db, table.SchemaName, existingTableName, trigger, columnNames, tx, cancellationToken)
                .ConfigureAwait(false);
            if (used.Count == 0)
            {
                continue;
            }

            var declared = declaredTriggers.Find(d => d.PreviousNames.Prepend(d.Name).Any(n => IsTriggerNamed(trigger, n)));
            await ExecuteTogetherAsync(
                    db,
                    declared is null
                        ? SqlDropTrigger(table.SchemaName, existingTableName, trigger)
                        : SqlReleaseTrigger(table.SchemaName, existingTableName, trigger, table.TableName, declared),
                    tx,
                    cancellationToken
                )
                .ConfigureAwait(false);
            released.Add(
                (
                    table,
                    new DmProviderElementChange(ProviderType, "trigger", trigger.Name, DmProviderElementChangeType.Dropped)
                    {
                        RestoreStatements = declared is null ? [] : SqlRestoreTrigger(table.SchemaName, table.TableName, trigger, declared),
                    }
                )
            );
        }

        return released;
    }

    /// <summary>
    /// Adds the changes that would break a trigger that the model does not have.
    /// </summary>
    /// <param name="refusals">The changes that the database itself refuses.</param>
    /// <param name="db">The database connection.</param>
    /// <param name="table">The table, as it is in the database.</param>
    /// <param name="release">The models whose elements step aside for a change, or null when none do.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The refusals.</returns>
    protected async Task<DmChangeRefusals> AddTriggerRefusalsAsync(
        DmChangeRefusals refusals,
        IDbConnection db,
        DmTable table,
        DmChangeRelease? release,
        IDbTransaction? tx,
        CancellationToken cancellationToken
    )
    {
        ArgumentNullException.ThrowIfNull(table);
        var triggers = await GetTriggersAsync(db, table.SchemaName, table.TableName, null, tx, cancellationToken)
            .ConfigureAwait(false);
        if (release is not null)
        {
            triggers = [.. triggers.Except(GetKnownTriggers(release.Table, triggers, release.AppliesDrops).Where(t => t.OtherFeatures is null))];
        }

        var users = new List<(string Column, string Trigger)>();
        foreach (var trigger in triggers)
        {
            var used = await GetTriggerColumnsAsync(
                    db,
                    table.SchemaName,
                    table.TableName,
                    trigger,
                    [.. table.Columns.Select(c => c.ColumnName)],
                    tx,
                    cancellationToken
                )
                .ConfigureAwait(false);
            users.AddRange(used.Select(c => (c, trigger.Name)));
        }

        return users.Count == 0
            ? refusals
            : new DmTriggerChangeRefusals(
                refusals,
                users.ToLookup(u => u.Column, u => u.Trigger, StringComparer.OrdinalIgnoreCase),
                TriggersFollowColumnRenames
            );
    }

    /// <summary>
    /// Finds which of the given columns of its table a trigger uses.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="schemaName">The schema of the table.</param>
    /// <param name="tableName">The table, as it is named in the database.</param>
    /// <param name="stored">The trigger, as it was read.</param>
    /// <param name="columnNames">The columns to look for.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The columns.</returns>
    protected virtual Task<List<string>> GetTriggerColumnsAsync(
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
        var condition = stored.GetFeatures().FirstOrDefault(f => f.Key == "condition").Value;
        var updated = stored.GetFeatures().FirstOrDefault(f => f.Key == "columns").Value?.Split(", ") ?? [];
        var sql = $"{condition}\n{stored.StoredSql}";

        // A statement in the body can also use the table itself, or its rows under a name of their own
        List<string?> rowNames =
        [
            tableName,
            .. stored.GetFeatures().Where(f => f.Key is "old table" or "new table").Select(f => f.Value),
        ];
        var namesRows = rowNames.Exists(n => n is not null && SqlExpressionText.Mentions(stored.StoredSql, n));
        return Task.FromResult(
            columnNames
                .Where(c =>
                    updated.Contains(c, StringComparer.OrdinalIgnoreCase)
                    || (namesRows && SqlExpressionText.Mentions(stored.StoredSql, c))
                    || UsesRowColumn(sql, c)
                )
                .ToList()
        );
    }

    /// <summary>
    /// Determines whether the text of a trigger uses a column of the row, as <c>NEW.name</c> or <c>OLD.name</c>.
    /// </summary>
    /// <param name="sql">The text.</param>
    /// <param name="columnName">The column.</param>
    /// <returns><c>true</c> if it does; otherwise, <c>false</c>.</returns>
    protected static bool UsesRowColumn(string? sql, string columnName) =>
        sql is not null
        && Regex.IsMatch(
            sql,
            $@"\b(?:new|old)\s*\.\s*[""`\[]?{Regex.Escape(columnName)}(?!\w)",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant
        );

    private static DmSchemaDrift TriggerDrift(DmProviderTrigger stored, DmProviderTrigger? declared, string description) =>
        new(
            DmSchemaElementType.ProviderElement,
            declared?.Name ?? stored.Name,
            declared is null ? "absent" : DescribeTrigger(declared),
            DescribeTrigger(stored),
            $"Trigger '{declared?.Name ?? stored.Name}' {description}."
        );

    private static string DescribeTrigger(DmProviderTrigger trigger) =>
        string.Join("; ", trigger.GetFeatures().Where(f => f.Value is not null).Select(f => $"{f.Key}: {f.Value}"));

    private (List<DmProviderTrigger> Declared, List<string> Dropped) GetOwnTriggers(DmTable table)
    {
        var own = table.ProviderElements.Where(e => e.ProviderType == ProviderType).ToList();
        return (
            own.OfType<DmProviderTrigger>().ToList(),
            own.OfType<DmDroppedTrigger>().Select(t => t.Name).ToList()
        );
    }

    /// <summary>
    /// Gets the stored triggers that the model creates again, and those that it drops.
    /// </summary>
    private List<DmProviderTrigger> GetKnownTriggers(DmTable model, List<DmProviderTrigger> stored, bool applyDrops)
    {
        var (declared, dropped) = GetOwnTriggers(model);
        return declared
            .Select(d =>
                d.PreviousNames.Prepend(d.Name).Select(n => FindTrigger(stored, n)).FirstOrDefault(t => t is not null)
            )
            .Concat(applyDrops ? dropped.Select(d => FindTrigger(stored, d)) : [])
            .OfType<DmProviderTrigger>()
            .Distinct()
            .ToList();
    }

    /// <summary>
    /// Refuses declarations that contradict each other.
    /// </summary>
    private void CheckTriggerNames(DmTable table, List<DmProviderTrigger> declared, List<string> dropped)
    {
        InvalidOperationException Refuse(string reason) => new($"The model for table '{table.TableName}' {reason}.");

        var names = StringComparer.OrdinalIgnoreCase;
        var current = declared.ConvertAll(t => NormalizeName(t.Name));
        if (current.GroupBy(n => n, names).FirstOrDefault(g => g.Count() > 1) is { } twice)
        {
            throw Refuse($"declares the trigger '{twice.Key}' more than once");
        }

        var previous = declared.SelectMany(t => t.PreviousNames).Select(NormalizeName).ToList();
        if (previous.Find(p => current.Contains(p, names)) is { } both)
        {
            throw Refuse($"has the trigger '{both}', and also declares it as a previous name");
        }

        if (dropped.Find(d => current.Concat(previous).Contains(NormalizeName(d), names)) is { } contradiction)
        {
            throw Refuse($"declares the trigger '{contradiction}' as dropped, but still has it or renames it");
        }
    }

    private void RequireOwnTrigger(DmProviderTrigger trigger, string tableName)
    {
        ArgumentNullException.ThrowIfNull(trigger);
        if (trigger.ProviderType != ProviderType)
        {
            throw new ArgumentException(
                $"Trigger '{trigger.Name}' is for {trigger.ProviderType}, and the connection is to {ProviderType}.",
                nameof(trigger)
            );
        }

        RequireSupportedName("trigger", trigger.Name, tableName);
    }

    /// <summary>
    /// Finds a trigger by its exact name, or else by the name DapperMatic gives it.
    /// </summary>
    private DmProviderTrigger? FindTrigger(List<DmProviderTrigger> stored, string triggerName) =>
        stored.Find(t => t.Name == triggerName) ?? stored.Find(t => IsTriggerNamed(t, triggerName));

    private bool IsTriggerNamed(DmProviderTrigger stored, string triggerName) =>
        stored.Name.Equals(triggerName, StringComparison.OrdinalIgnoreCase)
        || stored.Name.Equals(NormalizeName(triggerName), StringComparison.OrdinalIgnoreCase);

    private DmProviderElementChange TriggerChange(string name, DmProviderElementChangeType type, string? description = null) =>
        new(ProviderType, "trigger", name, type, description);
}

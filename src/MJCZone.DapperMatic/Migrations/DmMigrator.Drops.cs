using System.Data;
using MJCZone.DapperMatic.Migrations.Internal;
using MJCZone.DapperMatic.Models;
using MJCZone.DapperMatic.Providers;

namespace MJCZone.DapperMatic.Migrations;

/// <summary>
/// Drops: tables the application no longer has, and columns, constraints and indexes its models declare as dropped.
/// </summary>
public sealed partial class DmMigrator
{
    /// <summary>
    /// What the ledger records instead of a fingerprint for a table that was dropped.
    /// </summary>
    private const string DroppedMark = "dropped";

    /// <summary>
    /// What the ledger has instead of a fingerprint for a table whose first model is not complete yet.
    /// </summary>
    private const string PendingMark = "pending";

    private readonly List<(string? SchemaName, string TableName)> _drops = [];

    /// <summary>
    /// Declares a table that the application no longer has. The next run drops it, with its data, if it exists.
    /// </summary>
    /// <param name="tableName">The table, in the default schema. <see cref="MigrateSchemasAsync"/> drops it from every
    /// schema in its list.</param>
    /// <returns>This migrator.</returns>
    /// <remarks>
    /// <para>
    /// The table is dropped once. The ledger records it, so a table created under the same name later is left alone,
    /// even by a forced run. An
    /// older version of the application that still has the table's model does not create it again, unless this version was
    /// the first to migrate the schema: its ledger then knows no model of the table.
    /// </para>
    /// <para>
    /// A table that something else still uses, such as another table's foreign key, is not dropped, and the next run
    /// tries again. Hooks do not run for a dropped table. See <see cref="DmMigrationOptions.ApplyDrops"/>.
    /// </para>
    /// </remarks>
    public DmMigrator DropTable(string tableName) => DropTable(null, tableName);

    /// <summary>
    /// Declares a table that the application no longer has. The next run drops it, with its data, if it exists.
    /// </summary>
    /// <param name="schemaName">The table's schema, or null for the default one.</param>
    /// <param name="tableName">The table.</param>
    /// <returns>This migrator.</returns>
    /// <remarks>See <see cref="DropTable(string)"/>.</remarks>
    public DmMigrator DropTable(string? schemaName, string tableName)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(tableName);
        _drops.Add((schemaName, tableName));
        return this;
    }

    // Whether an element that reconciliation reports as blocked is one the model declares as dropped.
    private static bool IsDeclaredDrop(DmTable model, DmSchemaAddition blocked)
    {
        var names = StringComparer.OrdinalIgnoreCase;
        return blocked.ElementType == DmSchemaElementType.Column
            ? model.DroppedColumns.Contains(blocked.Name, names)
            : model.DroppedConstraints.Contains(blocked.Name, names) || model.DroppedIndexes.Contains(blocked.Name, names);
    }

    // Whether a model has an element with one of the names, its own or the one the database gives it. Only SQL Server
    // stores the name of a default.
    private static bool HasAnyOf(DmTable model, IReadOnlyList<string> names)
    {
        var table = model.TableName;
        return model
            .Columns.SelectMany(c => new[]
            {
                c.ColumnName,
                DbProviderUtils.GenerateDefaultConstraintName(table, c.ColumnName),
                c.IsIndexed ? DbProviderUtils.GenerateIndexName(table, c.ColumnName) : null,
                c.IsUnique ? DbProviderUtils.GenerateUniqueConstraintName(table, c.ColumnName) : null,
                DbProviderUtils.GenerateCheckConstraintName(table, c.ColumnName),
            })
            .Concat(model.Indexes.Select(i => i.IndexName))
            .Concat(model.UniqueConstraints.Select(c => c.ConstraintName))
            .Concat(model.CheckConstraints.Select(c => c.ConstraintName))
            .Concat(model.DefaultConstraints.Select(c => c.ConstraintName))
            .Concat(model.ForeignKeyConstraints.Select(c => c.ConstraintName))
            .Concat(model.ProviderElements.Where(e => !e.IsDrop).Select(e => e.Name))
            .Any(name => name is not null && names.Contains(name, StringComparer.OrdinalIgnoreCase));
    }

    // The declared tables that have not been dropped yet. A contradiction is refused whatever the ledger says.
    private List<TableDrop> PendingDrops(
        IDbConnection db,
        TableStateLedger ledger,
        List<(DmTable Table, string Fingerprint)> fingerprints,
        Dictionary<string, LedgerRow> rows
    )
    {
        foreach (var (table, _) in fingerprints)
        {
            DbConnectionExtensions.RefuseContradictoryDrops(table);
        }

        var pending = new Dictionary<string, TableDrop>(StringComparer.OrdinalIgnoreCase);
        foreach (var (schemaName, tableName) in _drops)
        {
            var key = TableStateLedger.GetTableKey(db, schemaName, tableName);
            if (key == TableStateLedger.GetTableKey(db, ledger.SchemaName, ledger.TableName))
            {
                throw new InvalidOperationException($"Table '{key}' is the migration ledger, so the migrator cannot drop it.");
            }

            var model = fingerprints
                .Select(f => f.Table)
                .FirstOrDefault(t => t.PreviousNames.Prepend(t.TableName).Any(n => TableStateLedger.GetTableKey(db, t.SchemaName, n) == key));
            if (model is not null)
            {
                throw new InvalidOperationException(
                    $"Table '{key}' is declared as dropped, but a registered model has it as the name or a previous name of "
                        + $"'{model.TableName}'."
                );
            }

            // Dropped once, it can have been created again since, by a newer version of the application
            if (Options.ApplyDrops && !(rows.TryGetValue(key, out var row) && WasDropped(row, "Table")))
            {
                pending[key] = new TableDrop(schemaName, tableName, key);
            }
        }

        return [.. pending.Values];
    }

    /// <summary>
    /// Drops the declared tables, and tries again whatever was blocked in the registered ones, until nothing more can be
    /// dropped: dropping one thing can free another, in any order.
    /// </summary>
    private async Task<List<DmTableDropResult>> DropAsync(
        IDbConnection db,
        IDbTransaction? tx,
        TableStateLedger ledger,
        List<TableDrop> drops,
        List<DmTableState> changing,
        List<DmTable> withElements,
        Dictionary<string, DmTableReconciliationResult> reconciliations,
        Dictionary<string, LedgerRow> rows,
        CancellationToken cancellationToken
    )
    {
        var results = new Dictionary<string, DmTableDropResult>(StringComparer.OrdinalIgnoreCase);
        var remaining = drops.ToList();

        var progress = true;
        while (progress)
        {
            progress = false;
            foreach (var drop in remaining.ToList())
            {
                var result = await DropTableAsync(db, tx, drop, cancellationToken).ConfigureAwait(false);
                results[drop.TableKey] = result;
                if (result.Blocked is null)
                {
                    remaining.Remove(drop);
                    progress |= result.Dropped;
                    await RecordDroppedAsync(db, tx, ledger, drop, rows, cancellationToken).ConfigureAwait(false);
                }
            }

            if (!progress && remaining.Count > 1)
            {
                foreach (var drop in await DropCycleAsync(db, tx, remaining, cancellationToken).ConfigureAwait(false))
                {
                    results[drop.TableKey] = new DmTableDropResult { TableKey = drop.TableKey, Dropped = true };
                    remaining.Remove(drop);
                    progress = true;
                    await RecordDroppedAsync(db, tx, ledger, drop, rows, cancellationToken).ConfigureAwait(false);
                }
            }

            foreach (var state in changing)
            {
                var before = reconciliations[state.TableKey];
                if (!Options.ApplyDrops || !before.Blocked.Any(b => IsDeclaredDrop(state.Model, b)))
                {
                    continue;
                }

                var again = await db.ReconcileTableAsync(
                        state.Model,
                        DmReconcileElements.None,
                        applySafeAlterations: false,
                        applyDrops: true,
                        providerElementsFollow: true,
                        tx,
                        cancellationToken,
                        withElements
                    )
                    .ConfigureAwait(false);
                await RecordReplacedAsync(db, tx, ledger, state, [], again.Dropped, rows, cancellationToken).ConfigureAwait(false);
                progress |= again.Dropped.Count > 0;
                reconciliations[state.TableKey] = new DmTableReconciliationResult
                {
                    SchemaName = before.SchemaName,
                    TableName = before.TableName,
                    TableCreated = before.TableCreated,
                    Applied = before.Applied,
                    Altered = before.Altered,
                    Renamed = before.Renamed,
                    Dropped = [.. before.Dropped, .. again.Dropped],
                    ReplacedIndexes = before.ReplacedIndexes,
                    UpdatedGeneratedColumns = before.UpdatedGeneratedColumns,
                    UpdatedCollations = before.UpdatedCollations,
                    UpdatedComments = before.UpdatedComments,
                    ReducedIndexes = before.ReducedIndexes,
                    IgnoredIndexes = before.IgnoredIndexes,
                    Drift = before.Drift,
                    Blocked =
                    [
                        .. before.Blocked.Where(b => !IsDeclaredDrop(state.Model, b)),
                        .. again.Blocked.Where(b => IsDeclaredDrop(state.Model, b)),
                    ],
                    ReleasedProviderElements = [.. before.ReleasedProviderElements, .. again.ReleasedProviderElements],
                    ReleasedElsewhere = [.. before.ReleasedElsewhere, .. again.ReleasedElsewhere],
                };
            }
        }

        return [.. drops.Select(d => results[d.TableKey])];
    }

    /// <summary>
    /// Drops tables that reference each other, which no order of dropping them one by one resolves.
    /// </summary>
    /// <returns>The dropped tables. None when something else still uses them.</returns>
    private static async Task<List<TableDrop>> DropCycleAsync(
        IDbConnection db,
        IDbTransaction? tx,
        List<TableDrop> drops,
        CancellationToken cancellationToken
    )
    {
        var methods = DatabaseMethodsProvider.GetMethods(db);
        var tables = new List<(TableDrop Drop, DmTable Table, List<string> ReferencedBy)>();
        foreach (var drop in drops)
        {
            if (await methods.GetTableAsync(db, drop.SchemaName, drop.TableName, tx, cancellationToken).ConfigureAwait(false) is not { } table)
            {
                continue;
            }

            var refusals = await methods.GetChangeRefusalsAsync(db, table, tx: tx, cancellationToken: cancellationToken).ConfigureAwait(false);
            if (refusals.ForTableDrop() is null)
            {
                var references = await DbConnectionExtensions
                    .GetForeignKeysToAsync(db, drop.SchemaName, table, tx, cancellationToken)
                    .ConfigureAwait(false);
                tables.Add((drop, table, [.. references.Select(r => TableStateLedger.GetTableKey(db, r.SchemaName, r.TableName))]));
            }
        }

        // Only tables that nothing outside the group references: a foreign key goes only along with its table.
        while (tables.RemoveAll(t => t.ReferencedBy.Any(key => !tables.Any(o => o.Drop.TableKey == key))) > 0)
        {
        }

        if (tables.Count == 0)
        {
            return [];
        }

        var refusal = await methods
            .TryChangeAsync(
                db,
                async () =>
                {
                    foreach (var (drop, table, _) in tables)
                    {
                        foreach (var fk in table.ForeignKeyConstraints)
                        {
                            await db.DropForeignKeyConstraintIfExistsAsync(drop.SchemaName, drop.TableName, fk.ConstraintName, tx, cancellationToken)
                                .ConfigureAwait(false);
                        }
                    }

                    foreach (var (drop, _, _) in tables)
                    {
                        await methods.DropOnlyTableIfExistsAsync(db, drop.SchemaName, drop.TableName, tx, cancellationToken).ConfigureAwait(false);
                    }
                },
                tx,
                cancellationToken
            )
            .ConfigureAwait(false);
        return refusal is null ? [.. tables.Select(t => t.Drop)] : [];
    }

    private static async Task<DmTableDropResult> DropTableAsync(
        IDbConnection db,
        IDbTransaction? tx,
        TableDrop drop,
        CancellationToken cancellationToken
    )
    {
        DmTableDropResult Blocked(string reason) => new() { TableKey = drop.TableKey, Blocked = reason };

        var methods = DatabaseMethodsProvider.GetMethods(db);
        var table = await methods.GetTableAsync(db, drop.SchemaName, drop.TableName, tx, cancellationToken).ConfigureAwait(false);
        if (table is null)
        {
            return new DmTableDropResult { TableKey = drop.TableKey };
        }

        // SQLite, whose foreign keys are off during a run, would drop the table and leave them pointing at nothing.
        var references = await DbConnectionExtensions
            .GetForeignKeysToAsync(db, drop.SchemaName, table, tx, cancellationToken)
            .ConfigureAwait(false);
        if (references.FirstOrDefault(r => TableStateLedger.GetTableKey(db, r.SchemaName, r.TableName) != drop.TableKey) is { } reference)
        {
            return Blocked($"{reference} references it");
        }

        var refusals = await methods.GetChangeRefusalsAsync(db, table, tx: tx, cancellationToken: cancellationToken).ConfigureAwait(false);
        if (refusals.ForTableDrop() is { } reason)
        {
            return Blocked(reason);
        }

        var refusal = await methods
            .TryChangeAsync(
                db,
                () => methods.DropOnlyTableIfExistsAsync(db, drop.SchemaName, drop.TableName, tx, cancellationToken),
                tx,
                cancellationToken
            )
            .ConfigureAwait(false);
        return refusal is null ? new DmTableDropResult { TableKey = drop.TableKey, Dropped = true } : Blocked(refusal);
    }

    /// <summary>
    /// Records that a table was dropped, so that later runs leave its name alone. The model last recorded for it is
    /// superseded, so an older version of the application does not create the table again.
    /// </summary>
    private async Task RecordDroppedAsync(
        IDbConnection db,
        IDbTransaction? tx,
        TableStateLedger ledger,
        TableDrop drop,
        Dictionary<string, LedgerRow> rows,
        CancellationToken cancellationToken
    )
    {
        rows.TryGetValue(drop.TableKey, out var row);
        var history = RenameHistory.Parse(row?.RenameHistory);
        if (row?.ModelHash != DroppedMark)
        {
            history.Add(new RenameHistoryEntry(RecordedModel(row), DateTime.UtcNow, [$"dropped Table '{drop.TableName}'"]));
        }

        var serialized = RenameHistory.Serialize(history);
        await ledger
            .WriteAsync(db, tx, drop.TableName, drop.TableKey, DroppedMark, serialized, exists: row is not null, Options.AppliedBy, cancellationToken)
            .ConfigureAwait(false);
        rows[drop.TableKey] = new LedgerRow(drop.TableKey, DroppedMark, serialized);
    }

    private sealed class TableDrop(string? schemaName, string tableName, string tableKey)
    {
        public string? SchemaName { get; } = schemaName;

        public string TableName { get; } = tableName;

        public string TableKey { get; } = tableKey;
    }
}

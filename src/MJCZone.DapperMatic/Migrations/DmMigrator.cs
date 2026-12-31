using System.Data;
using System.Data.Common;
using System.Globalization;
using System.Reflection;
using System.Security.Cryptography;
using Dapper;
using MJCZone.DapperMatic.DataAnnotations;
using MJCZone.DapperMatic.Migrations.Internal;
using MJCZone.DapperMatic.Models;
using MJCZone.DapperMatic.Providers;

namespace MJCZone.DapperMatic.Migrations;

/// <summary>
/// Keeps a database's tables in line with their models, reconciling only the tables whose model changed since
/// they were last reconciled.
/// </summary>
/// <remarks>
/// <para>
/// Each table's model fingerprint (see <see cref="DmTableFingerprint"/>) is recorded in a ledger table once the
/// table has been reconciled with nothing left blocked. A later run compares fingerprints first and reconciles
/// only the tables whose model differs, so an application whose models have not changed starts with one ledger
/// query instead of reading every table back from the database.
/// </para>
/// <para>
/// Reconciling is what <see cref="DbConnectionExtensions.ReconcileTableAsync(IDbConnection, DmTable, DmReconcileElements, bool, bool, bool, bool, bool, bool, IDbTransaction?, CancellationToken)"/>
/// does: it adds what is missing, renames what is declared through previous names, and, unless
/// <see cref="DmMigrationOptions.ApplySafeAlterations"/> or <see cref="DmMigrationOptions.ApplyDrops"/> is off, makes safe
/// column alterations and drops what is declared as dropped. Across the tables of one run, foreign keys are
/// added after everything else, so tables can reference each other, in any order, and in cycles.
/// </para>
/// <para>
/// On SQL Server, PostgreSQL and SQLite a run is one transaction: it applies and records everything, or, if
/// anything throws, nothing. MySQL and MariaDB commit each DDL statement as it runs, so there a table is
/// recorded only after its changes are made, and a run that fails part-way leaves the unrecorded tables to be
/// reconciled again next time.
/// </para>
/// </remarks>
public sealed partial class DmMigrator
{
    private readonly List<DmTable> _tables = [];

    // How many runs of one MigrateSchemasAsync call can go at the same time.
    private int _runsAtOnce = 1;

    /// <summary>
    /// Initializes a new instance of the <see cref="DmMigrator"/> class.
    /// </summary>
    /// <param name="options">The options, or null for the defaults.</param>
    public DmMigrator(DmMigrationOptions? options = null)
    {
        Options = options ?? new DmMigrationOptions();
    }

    /// <summary>
    /// Gets the options.
    /// </summary>
    public DmMigrationOptions Options { get; }

    /// <summary>
    /// Gets the registered table models, in the order registered.
    /// </summary>
    public IReadOnlyList<DmTable> Tables => _tables;

    /// <summary>
    /// Registers the table a class describes.
    /// </summary>
    /// <typeparam name="T">The class, as <see cref="DmTableFactory"/> reads it.</typeparam>
    /// <returns>This migrator.</returns>
    public DmMigrator AddTable<T>() => AddTable(typeof(T));

    /// <summary>
    /// Registers the table a class describes.
    /// </summary>
    /// <param name="type">The class, as <see cref="DmTableFactory"/> reads it.</param>
    /// <returns>This migrator.</returns>
    public DmMigrator AddTable(Type type)
    {
        ArgumentNullException.ThrowIfNull(type);
        var table = DmTableFactory.GetTable(type);
        return Register(table, type, table);
    }

    /// <summary>
    /// Registers a table model.
    /// </summary>
    /// <param name="table">The model.</param>
    /// <returns>This migrator.</returns>
    /// <exception cref="ArgumentException">A model for the same table is registered already.</exception>
    public DmMigrator AddTable(DmTable table) => Register(table, null, table);

    /// <summary>
    /// Registers every class in an assembly marked with <see cref="DmTableAttribute"/>.
    /// </summary>
    /// <param name="assembly">The assembly.</param>
    /// <param name="predicate">Which of those classes to register, such as the ones in one namespace when an
    /// assembly holds the models of more than one database. Null registers them all.</param>
    /// <returns>This migrator.</returns>
    /// <remarks>
    /// Classes are registered in order of their full name, so the order does not depend on how the compiler laid
    /// the assembly out. Prefer <see cref="AddTable{T}"/> in a trimmed application, where scanning can miss types.
    /// </remarks>
    public DmMigrator AddTablesFromAssembly(Assembly assembly, Func<Type, bool>? predicate = null)
    {
        ArgumentNullException.ThrowIfNull(assembly);

        foreach (
            var type in assembly
                .GetTypes()
                .Where(t => t is { IsClass: true, IsAbstract: false } && t.GetCustomAttribute<DmTableAttribute>() is not null)
                .Where(t => predicate is null || predicate(t))
                .OrderBy(t => t.FullName, StringComparer.Ordinal)
        )
        {
            AddTable(type);
        }

        return this;
    }

    /// <summary>
    /// Works out which tables a run would reconcile, from the ledger and the models alone. Nothing is changed and
    /// no lock is taken.
    /// </summary>
    /// <param name="db">The database connection. It is opened if it is closed, and closed again afterwards.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The plan.</returns>
    public async Task<DmMigrationPlan> GetPlanAsync(IDbConnection db, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(db);

        var fingerprints = ComputeFingerprints();
        var ledger = CreateLedger();
        var opened = await EnsureOpenAsync(db, cancellationToken).ConfigureAwait(false);
        try
        {
            var exists = await ledger.ExistsAsync(db, null, cancellationToken).ConfigureAwait(false);
            var rows = exists
                ? await ledger.ReadAsync(db, null, cancellationToken).ConfigureAwait(false)
                : new Dictionary<string, LedgerRow>();

            return new DmMigrationPlan
            {
                LedgerExists = exists,
                Tables = Classify(db, fingerprints, rows, force: false),
                TablesToDrop = [.. PendingDrops(db, ledger, fingerprints, rows).Select(d => d.TableKey)],
                Objects = [.. ClassifyObjects(db, rows, force: false).Select(o => o.State)],
                ObjectsToDrop = [.. PendingObjectDrops(db, rows).Select(d => d.Key)],
            };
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
    /// Reconciles every registered table whose model changed since it was last reconciled, and records the new
    /// fingerprints.
    /// </summary>
    /// <param name="db">The database connection, with no transaction open on it. It is opened if it is closed, and
    /// closed again afterwards.</param>
    /// <param name="force">True to reconcile every table whatever was recorded: the way to repair a table changed
    /// by hand, which a fingerprint of the model cannot notice. A forced run also reconciles models a rename
    /// or a drop superseded, so run it from the current version of the application.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>What the run did.</returns>
    /// <exception cref="TimeoutException">Another instance held the lock for longer than
    /// <see cref="DmMigrationOptions.LockTimeout"/>.</exception>
    /// <exception cref="DmMigrationException"><see cref="DmMigrationOptions.ThrowOnBlocked"/> is set and tables were
    /// left pending.</exception>
    public async Task<DmMigrationResult> MigrateAsync(
        IDbConnection db,
        bool force = false,
        CancellationToken cancellationToken = default
    )
    {
        ArgumentNullException.ThrowIfNull(db);
        RefuseHooksForUnregisteredModels();
        return await RunAsync(db, force, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// Returns a copy of a model whose foreign keys declared only on a column, as
    /// <c>[DmColumn(isForeignKey: true, referencedTableName: ...)]</c> declares them, are declared on the table too,
    /// under the name creating the column would give them, when they reference a table not created yet.
    /// </summary>
    /// <param name="model">The model.</param>
    /// <param name="notYetCreated">Whether a table, given its schema and its name, is another one that the run has still to reconcile.</param>
    /// <returns>The model itself when it has no such foreign keys, otherwise a copy with them.</returns>
    /// <remarks>
    /// Reconciliation adds a column's foreign key only along with the column. One that references a table the run
    /// reconciles later, as with tables registered in the other order or referencing each other, is declared on the
    /// table instead: left out of the first half of the run, which would otherwise create the column referencing a
    /// table that does not exist yet, and added by the second. The others are created with their columns, in one
    /// statement, as before: on SQL Server, adding them separately makes runs in parallel schemas deadlock on the
    /// catalog.
    /// </remarks>
    internal static DmTable WithColumnForeignKeysDeclared(DmTable model, Func<string?, string, bool> notYetCreated)
    {
        var declared = model
            .ForeignKeyConstraints.SelectMany(fk => fk.SourceColumns)
            .Select(c => c.ColumnName)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        var columnOnly = model
            .Columns.Where(c =>
                c.IsForeignKey
                && !string.IsNullOrWhiteSpace(c.ReferencedTableName)
                && !string.IsNullOrWhiteSpace(c.ReferencedColumnName)
                && !declared.Contains(c.ColumnName)
                && notYetCreated(c.ReferencedSchemaName ?? model.SchemaName, c.ReferencedTableName)
            )
            .ToList();
        if (columnOnly.Count == 0)
        {
            return model;
        }

        return new DmTable
        {
            SchemaName = model.SchemaName,
            TableName = model.TableName,
            Comment = model.Comment,
            PreviousNames = model.PreviousNames,
            DroppedColumns = model.DroppedColumns,
            DroppedConstraints = model.DroppedConstraints,
            DroppedIndexes = model.DroppedIndexes,
            ProviderElements = model.ProviderElements,
            Columns = model.Columns,
            PrimaryKeyConstraint = model.PrimaryKeyConstraint,
            CheckConstraints = model.CheckConstraints,
            DefaultConstraints = model.DefaultConstraints,
            UniqueConstraints = model.UniqueConstraints,
            ForeignKeyConstraints =
            [
                .. model.ForeignKeyConstraints,
                .. columnOnly.Select(c => new DmForeignKeyConstraint(
                    model.SchemaName,
                    model.TableName,
                    DbProviderUtils.GenerateForeignKeyConstraintName(model.TableName, c.ColumnName, c.ReferencedTableName!, c.ReferencedColumnName!),
                    [new DmOrderedColumn(c.ColumnName)],
                    c.ReferencedTableName!,
                    [new DmOrderedColumn(c.ReferencedColumnName!)],
                    c.OnDelete ?? DmForeignKeyAction.NoAction,
                    c.OnUpdate ?? DmForeignKeyAction.NoAction,
                    c.ReferencedSchemaName
                )),
            ],
            Indexes = model.Indexes,
        };
    }

    /// <summary>
    /// Returns a copy of a model without its foreign keys, for the first half of a run.
    /// </summary>
    /// <param name="model">The model.</param>
    /// <returns>The model itself when it has no foreign keys, otherwise a copy without them.</returns>
    /// <remarks>
    /// Columns that a foreign key uses lose their foreign key flag too, since adding such a column would create
    /// its foreign key along with it. A flagged column with no foreign key declared on the table keeps its flag:
    /// that foreign key exists only through the column, so it is created the way reconciliation creates it.
    /// </remarks>
    internal static DmTable WithoutForeignKeys(DmTable model)
    {
        if (model.ForeignKeyConstraints.Count == 0)
        {
            return model;
        }

        var foreignKeyColumns = model
            .ForeignKeyConstraints.SelectMany(fk => fk.SourceColumns)
            .Select(c => c.ColumnName)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        return new DmTable
        {
            SchemaName = model.SchemaName,
            TableName = model.TableName,
            Comment = model.Comment,
            PreviousNames = model.PreviousNames,
            DroppedColumns = model.DroppedColumns,
            DroppedConstraints = model.DroppedConstraints,
            DroppedIndexes = model.DroppedIndexes,
            ProviderElements = model.ProviderElements,
            Columns =
            [
                .. model.Columns.Select(c =>
                {
                    if (!c.IsForeignKey || !foreignKeyColumns.Contains(c.ColumnName))
                    {
                        return c;
                    }

                    // A copy: the model's column is cached by DmTableFactory and shared process-wide.
                    var copy = c.Copy();
                    copy.IsForeignKey = false;
                    return copy;
                }),
            ],
            PrimaryKeyConstraint = model.PrimaryKeyConstraint,
            CheckConstraints = model.CheckConstraints,
            DefaultConstraints = model.DefaultConstraints,
            UniqueConstraints = model.UniqueConstraints,
            Indexes = model.Indexes,
        };
    }

    // The fast path's result when no model changed, or null to take the lock. It waits for no other instance's rows: a
    // row it cannot read at once sends the run to the locked path, which waits for the lock instead.
    private Task<DmMigrationResult?> FastPathAsync(
        IDbConnection db,
        TableStateLedger ledger,
        List<(DmTable Table, string Fingerprint)> fingerprints,
        CancellationToken cancellationToken
    )
    {
        return DatabaseMethodsProvider.GetMethods(db).ReadWithoutWaitingAsync(db, ReadAsync, cancellationToken);

        async Task<DmMigrationResult?> ReadAsync()
        {
            if (!await ledger.ExistsAsync(db, null, cancellationToken).ConfigureAwait(false))
            {
                return null;
            }

            var rows = await ledger.ReadAsync(db, null, cancellationToken).ConfigureAwait(false);
            var states = Classify(db, fingerprints, rows, force: false);
            var drops = PendingDrops(db, ledger, fingerprints, rows);
            var objects = ClassifyObjects(db, rows, force: false).ConvertAll(o => o.State);
            return
                drops.Count > 0
                || states.Any(s => s.NeedsReconcile)
                || objects.Any(o => o.NeedsApply)
                || PendingObjectDrops(db, rows).Count > 0
                ? null
                : new DmMigrationResult
                {
                    Tables = [.. states.Select(s => NotReconciled(s))],
                    Objects =
                    [
                        .. objects.Select(o => new DmObjectMigrationResult
                        {
                            State = o,
                            Outcome =
                                o.Status == DmTableStatus.Superseded
                                    ? DmObjectMigrationOutcome.Superseded
                                    : DmObjectMigrationOutcome.Unchanged,
                        }),
                    ],
                };
        }
    }

    private static async Task<bool> EnsureOpenAsync(IDbConnection db, CancellationToken cancellationToken)
    {
        if (db.State == ConnectionState.Open)
        {
            return false;
        }

        if (db is DbConnection connection)
        {
            await connection.OpenAsync(cancellationToken).ConfigureAwait(false);
        }
        else
        {
            db.Open();
        }

        return true;
    }

    private static DmTableMigrationResult NotReconciled(DmTableState state, DmTableReconciliationResult? reconciliation = null) =>
        new()
        {
            State = state,
            Outcome =
                state.Status == DmTableStatus.Superseded
                    ? DmTableMigrationOutcome.Superseded
                    : DmTableMigrationOutcome.Unchanged,
            Reconciliation = reconciliation,
        };

    /// <summary>
    /// Combines a table's two reconciles: everything but foreign keys from the first, and only foreign keys from
    /// the second, which reports the rest again.
    /// </summary>
    private static DmTableReconciliationResult Merge(DmTableReconciliationResult first, DmTableReconciliationResult second)
    {
        static bool IsForeignKey(DmSchemaElementType type) => type == DmSchemaElementType.ForeignKeyConstraint;

        return new DmTableReconciliationResult
        {
            SchemaName = first.SchemaName,
            TableName = first.TableName,
            TableCreated = first.TableCreated,
            Applied = [.. first.Applied, .. second.Applied.Where(a => IsForeignKey(a.ElementType))],
            Altered = first.Altered,
            Renamed = [.. first.Renamed, .. second.Renamed.Where(r => IsForeignKey(r.ElementType))],
            Dropped = first.Dropped,
            ReplacedIndexes = first.ReplacedIndexes,
            UpdatedGeneratedColumns = first.UpdatedGeneratedColumns,
            UpdatedCollations = first.UpdatedCollations,
            UpdatedComments = first.UpdatedComments,
            ReducedIndexes = first.ReducedIndexes,
            IgnoredIndexes = first.IgnoredIndexes,
            Drift = [.. first.Drift, .. second.Drift.Where(d => IsForeignKey(d.ElementType))],
            Blocked = [.. first.Blocked, .. second.Blocked.Where(b => IsForeignKey(b.ElementType))],
            ProviderElementChanges = first.ProviderElementChanges,
            ReleasedProviderElements = first.ReleasedProviderElements,
            ReleasedElsewhere = first.ReleasedElsewhere,
        };
    }

    private string Describe(DmTableReconciliationResult result)
    {
        var parts = new List<string>();
        if (result.TableCreated)
        {
            parts.Add("created");
        }
        else
        {
            if (result.Renamed.Count > 0)
            {
                parts.Add($"{Count(result.Renamed.Count)} renamed");
            }

            if (result.Applied.Count > 0)
            {
                parts.Add($"{Count(result.Applied.Count)} added");
            }

            if (result.Altered.Count > 0)
            {
                parts.Add($"{Count(result.Altered.Count)} altered");
            }

            if (result.Dropped.Count > 0)
            {
                parts.Add($"dropped {string.Join(", ", result.Dropped)}");
            }

            if (result.ReplacedIndexes.Count > 0)
            {
                parts.Add($"replaced {string.Join("; ", result.ReplacedIndexes)}");
            }

            if (result.UpdatedGeneratedColumns.Count > 0)
            {
                parts.Add($"updated {string.Join("; ", result.UpdatedGeneratedColumns)}");
            }

            if (result.UpdatedCollations.Count > 0)
            {
                parts.Add($"updated {string.Join("; ", result.UpdatedCollations)}");
            }

            if (result.UpdatedComments.Count > 0)
            {
                parts.Add($"updated {string.Join("; ", result.UpdatedComments)}");
            }
        }

        if (result.ProviderElementChanges.Count > 0)
        {
            parts.Add(string.Join(", ", result.ProviderElementChanges));
        }

        var ignored = result
            .IgnoredProviderElements.Select(e => e.ToString())
            .Concat(result.IgnoredIndexes.Select(i => $"index '{i.IndexName}'"))
            .ToList();
        if (Options.LogIgnoredProviderElements && ignored.Count > 0)
        {
            parts.Add($"ignored {string.Join(", ", ignored)}, for another database");
        }

        if (result.Drift.Count > 0)
        {
            parts.Add($"{Count(result.Drift.Count)} drifted");
        }

        return parts.Count == 0 ? "nothing to do" : string.Join(", ", parts);

        static string Count(int n) => n.ToString(CultureInfo.InvariantCulture);
    }

    // MigrateAsync, once the hooks are checked. MigrateSchemasAsync checks them itself, since each of its runs has only
    // some of the tables.
    private async Task<DmMigrationResult> RunAsync(IDbConnection db, bool force, CancellationToken cancellationToken)
    {
        var fingerprints = ComputeFingerprints();
        var ledger = CreateLedger();
        var opened = await EnsureOpenAsync(db, cancellationToken).ConfigureAwait(false);
        var prepared = new List<(DmTable Table, DmProviderElementChange Change)>();
        try
        {
            for (var attempt = 0; ; attempt++)
            {
                try
                {
                    // The fast path: read the ledger without the lock, and if no model changed, finish without taking
                    // it. Every instance of an unchanged application starts with this one query.
                    if (!force && await FastPathAsync(db, ledger, fingerprints, cancellationToken).ConfigureAwait(false) is { } unchanged)
                    {
                        return Finish(unchanged);
                    }

                    prepared.AddRange(await PrepareAsync(db, ledger, fingerprints, force, cancellationToken).ConfigureAwait(false));
                    return Finish(
                        await MigrateUnderLockAsync(db, ledger, fingerprints, force, prepared, cancellationToken).ConfigureAwait(false)
                    );
                }
                catch (Exception exception) when (attempt < Options.DeadlockRetries && DmDatabaseErrors.IsDeadlock(exception))
                {
                    // The other transaction is finishing; a pause of each victim's own keeps them from meeting again.
                    var pause = RandomNumberGenerator.GetInt32(50, 250) * (attempt + 1);
                    Emit(
                        DmMigrationEventKind.Retrying,
                        DmMigrationEventLevel.Warning,
                        "The database chose the run as a deadlock victim and rolled it back; running it again in "
                            + $"{pause.ToString(CultureInfo.InvariantCulture)} ms (retry "
                            + $"{(attempt + 1).ToString(CultureInfo.InvariantCulture)} of "
                            + $"{Options.DeadlockRetries.ToString(CultureInfo.InvariantCulture)})."
                    );
                    await Task.Delay(pause, cancellationToken).ConfigureAwait(false);
                }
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

    private static bool IsSameDeclaration(DmProviderElement one, DmProviderElement other) =>
        ReferenceEquals(one, other)
        || (
            one.ProviderType == other.ProviderType
            && one.Kind == other.Kind
            && one.Name == other.Name
            && one.GetFacets().SequenceEqual(other.GetFacets())
        );

    // What the tables need that must be committed before the run can use it. Without the lock of the run, because that belongs to
    // its transaction. The provider keeps two runs from creating the same thing.
    private async Task<IReadOnlyList<(DmTable Table, DmProviderElementChange Change)>> PrepareAsync(
        IDbConnection db,
        TableStateLedger ledger,
        List<(DmTable Table, string Fingerprint)> fingerprints,
        bool force,
        CancellationToken cancellationToken
    )
    {
        var methods = DatabaseMethodsProvider.GetMethods(db);
        if (!fingerprints.Exists(f => f.Table.ProviderElements.Exists(e => e.ProviderType == methods.ProviderType)))
        {
            return [];
        }

        async Task<List<DmTable>?> ReadAsync()
        {
            var exists = await ledger.ExistsAsync(db, null, cancellationToken).ConfigureAwait(false);
            if (!exists && !Options.CreateLedgerIfMissing)
            {
                return null;
            }

            var rows = exists ? await ledger.ReadAsync(db, null, cancellationToken).ConfigureAwait(false) : [];
            return [.. Classify(db, fingerprints, rows, force).Where(s => s.NeedsReconcile).Select(s => s.Model)];
        }

        // Another instance's run can hold the rows. The run itself then waits for the lock, as long as the options say.
        var tables = await methods.ReadWithoutWaitingAsync(db, ReadAsync, cancellationToken).ConfigureAwait(false);
        return tables is null
            ? []
            : await methods.PrepareProviderElementsAsync(db, tables, cancellationToken).ConfigureAwait(false);
    }

    private DmMigrator Register(DmTable table, Type? modelType, DmTable source)
    {
        ArgumentNullException.ThrowIfNull(table);
        ArgumentException.ThrowIfNullOrWhiteSpace(table.TableName, nameof(table));

        if (
            _tables.Any(t =>
                string.Equals(t.SchemaName ?? string.Empty, table.SchemaName ?? string.Empty, StringComparison.OrdinalIgnoreCase)
                && t.TableName.Equals(table.TableName, StringComparison.OrdinalIgnoreCase)
            )
        )
        {
            throw new ArgumentException($"A model for table '{table.TableName}' is registered already.", nameof(table));
        }

        _tables.Add(table);
        _origins[table] = (modelType, source);
        return this;
    }

    private async Task<bool> NeedsForeignKeyTurnAsync(
        IDbConnection db,
        IDbTransaction? tx,
        TableStateLedger ledger,
        List<(DmTable Table, string Fingerprint)> fingerprints,
        bool force,
        CancellationToken cancellationToken
    )
    {
        if (_drops.Count == 0 && !fingerprints.Any(f => MayChangeForeignKeysToOtherSchemas(db, f.Table)))
        {
            return false;
        }

        var rows = await ledger.ExistsAsync(db, tx, cancellationToken).ConfigureAwait(false)
            ? await ledger.ReadAsync(db, tx, cancellationToken).ConfigureAwait(false)
            : [];
        return PendingDrops(db, ledger, fingerprints, rows).Count > 0
            || Classify(db, fingerprints, rows, force).Any(s => s.NeedsReconcile && MayChangeForeignKeysToOtherSchemas(db, s.Model));
    }

    // A dropped element may be such a foreign key, or take one along.
    private static bool MayChangeForeignKeysToOtherSchemas(IDbConnection db, DmTable model)
    {
        bool IsOther(string? schemaName) =>
            schemaName is not null
            && TableStateLedger.GetTableKey(db, schemaName, model.TableName) != TableStateLedger.GetTableKey(db, model.SchemaName, model.TableName);

        return model.ForeignKeyConstraints.Any(fk => IsOther(fk.ReferencedSchemaName))
            || model.Columns.Any(c => c.IsForeignKey && IsOther(c.ReferencedSchemaName))
            || model.DroppedColumns.Count > 0
            || model.DroppedConstraints.Count > 0;
    }

    private async Task<DmMigrationResult> MigrateUnderLockAsync(
        IDbConnection db,
        TableStateLedger ledger,
        List<(DmTable Table, string Fingerprint)> fingerprints,
        bool force,
        List<(DmTable Table, DmProviderElementChange Change)> prepared,
        CancellationToken cancellationToken
    )
    {
        var scope = DatabaseMethodsProvider.GetMethods(db).CreateMigrationScope(db);
        await using var disposing = scope.ConfigureAwait(false);
        try
        {
            await scope.BeginAsync(Options.LockTimeout).ConfigureAwait(false);
            var tx = scope.Transaction;

            if (Options.UseLock)
            {
                var name = MigrationLock.GetName(Options.LockName ?? $"{db.Database}\n{ledger.QualifiedName(db)}");
                await scope
                    .TakeLockAsync(
                        name,
                        Options.LockTimeout,
                        () =>
                            Emit(
                                DmMigrationEventKind.WaitingForLock,
                                DmMigrationEventLevel.Information,
                                $"Waiting up to {Options.LockTimeout} for another instance to finish migrating."
                            ),
                        cancellationToken
                    )
                    .ConfigureAwait(false);

                Emit(DmMigrationEventKind.LockAcquired, DmMigrationEventLevel.Debug, $"Took the migration lock '{name}'.");
            }

            // Before the first change, which creating the ledger is.
            if (await NeedsForeignKeyTurnAsync(db, tx, ledger, fingerprints, force, cancellationToken).ConfigureAwait(false))
            {
                // Every other run of the same MigrateSchemasAsync call can be ahead in the queue.
                var turnTimeout = Options.LockTimeout > TimeSpan.Zero && Options.LockTimeout < TimeSpan.FromHours(1)
                    ? Options.LockTimeout * _runsAtOnce
                    : Options.LockTimeout;
                await scope
                    .TakeForeignKeyTurnAsync(
                        turnTimeout,
                        () =>
                            Emit(
                                DmMigrationEventKind.WaitingForLock,
                                DmMigrationEventLevel.Information,
                                $"Waiting up to {turnTimeout} for a run in another schema that changes foreign keys."
                            ),
                        cancellationToken
                    )
                    .ConfigureAwait(false);
            }

            // Everything is read again under the lock: another instance may have migrated in the meantime.
            var ledgerCreated = false;
            if (!await ledger.ExistsAsync(db, tx, cancellationToken).ConfigureAwait(false))
            {
                if (!Options.CreateLedgerIfMissing)
                {
                    throw new InvalidOperationException(
                        $"The migration ledger {ledger.QualifiedName(db)} does not exist, and CreateLedgerIfMissing is off."
                    );
                }

                ledgerCreated = await ledger.CreateIfMissingAsync(db, tx, cancellationToken).ConfigureAwait(false);
                if (ledgerCreated)
                {
                    Emit(
                        DmMigrationEventKind.LedgerCreated,
                        DmMigrationEventLevel.Information,
                        $"Created the migration ledger {ledger.QualifiedName(db)}."
                    );
                }
            }

            var rows = await ledger.ReadAsync(db, tx, cancellationToken).ConfigureAwait(false);
            var states = Classify(db, fingerprints, rows, force);
            var drops = PendingDrops(db, ledger, fingerprints, rows);
            var objectRun = new ObjectRun(this, db, tx, ledger, rows, force);
            var (results, tableDrops) = await ReconcileAsync(db, tx, ledger, states, drops, rows, prepared, objectRun, cancellationToken)
                .ConfigureAwait(false);
            var (objects, objectDrops) = await objectRun.RecordAsync(cancellationToken).ConfigureAwait(false);

            // A table blocked outright, such as one found under two previous names, was never created.
            await scope
                .CheckTablesAsync(
                    results
                        .Where(r =>
                            r.Reconciliation is { } reconciliation
                            && !reconciliation.Blocked.Any(b => b.ElementType == DmSchemaElementType.Table)
                        )
                        .Select(r => r.State.Model.TableName),
                    cancellationToken
                )
                .ConfigureAwait(false);

            tx?.Commit();

            return new DmMigrationResult
            {
                LedgerCreated = ledgerCreated,
                LockTaken = Options.UseLock,
                Tables = results,
                TableDrops = tableDrops,
                Objects = objects,
                ObjectDrops = objectDrops,
            };
        }
        catch
        {
            try
            {
                scope.Transaction?.Rollback();
            }
            catch (Exception ex) when (ex is DbException or InvalidOperationException)
            {
                // The database may have ended the transaction itself. The error that caused it is the one worth reporting.
            }

            throw;
        }
    }

    /// <summary>
    /// Reconciles the tables that need it in two passes -- everything but foreign keys for every table, then the
    /// foreign keys -- and records each table that ends with nothing blocked. The hooks run before the first pass and
    /// after the second.
    /// </summary>
    private async Task<(List<DmTableMigrationResult> Tables, List<DmTableDropResult> Drops)> ReconcileAsync(
        IDbConnection db,
        IDbTransaction? tx,
        TableStateLedger ledger,
        List<DmTableState> states,
        List<TableDrop> drops,
        Dictionary<string, LedgerRow> rows,
        List<(DmTable Table, DmProviderElementChange Change)> prepared,
        ObjectRun objects,
        CancellationToken cancellationToken
    )
    {
        const DmReconcileElements firstPass = DmReconcileElements.All
            & ~DmReconcileElements.ForeignKeyConstraints
            & ~DmReconcileElements.ProviderElements;

        // The first pass leaves foreign keys out, so by the second every table and column a foreign key could
        // reference exists, whichever order the tables were registered in and even if they reference each other.
        var first = new Dictionary<string, DmTableReconciliationResult>(StringComparer.OrdinalIgnoreCase);
        var models = new Dictionary<string, DmTable>(StringComparer.OrdinalIgnoreCase);
        List<DmTableState> changing = [.. states.Where(s => s.NeedsReconcile)];

        // Policies on other tables can use a column too. Those of a model that a newer one replaced are not this run's to
        // drop and create again.
        List<DmTable> withElements =
        [
            .. states.Where(s => s.Status != DmTableStatus.Superseded && s.Model.ProviderElements.Count > 0).Select(s => s.Model),
        ];
        await RunHooksAsync(before: true, db, tx, changing, null, cancellationToken).ConfigureAwait(false);

        await objects.DropAsync(cancellationToken).ConfigureAwait(false);
        await objects.ApplyBeforeTablesAsync(cancellationToken).ConfigureAwait(false);
        await objects.ReleaseViewsAsync(changing.Select(s => s.Model), drops, cancellationToken).ConfigureAwait(false);

        var pending = changing.Select(s => s.TableKey).ToHashSet(StringComparer.Ordinal);
        foreach (var state in changing)
        {
            pending.Remove(state.TableKey);
            models[state.TableKey] = WithColumnForeignKeysDeclared(
                state.Model,
                (schema, name) => pending.Contains(TableStateLedger.GetTableKey(db, schema, name))
            );
            first[state.TableKey] = await db.ReconcileTableAsync(
                    WithoutForeignKeys(models[state.TableKey]),
                    firstPass,
                    Options.ApplySafeAlterations,
                    Options.ApplyDrops,
                    providerElementsFollow: true,
                    tx,
                    cancellationToken,
                    withElements,
                    replaceIndexes: Options.ReplaceIndexes,
                    updateGeneratedColumns: Options.UpdateGeneratedColumns,
                    updateCollations: Options.UpdateCollations,
                    updateComments: Options.UpdateComments
                )
                .ConfigureAwait(false);
            await RecordReplacedAsync(
                    db,
                    tx,
                    ledger,
                    state,
                    first[state.TableKey].Renamed,
                    first[state.TableKey].Dropped,
                    rows,
                    cancellationToken,
                    replacedIndexes: first[state.TableKey].ReplacedIndexes,
                    otherChanges:
                    [
                        .. first[state.TableKey].UpdatedGeneratedColumns.Select(u => $"updated {u}"),
                        .. first[state.TableKey].UpdatedCollations.Select(u => $"updated {u}"),
                    ]
                )
                .ConfigureAwait(false);
        }

        var reconciliations = new Dictionary<string, DmTableReconciliationResult>(StringComparer.OrdinalIgnoreCase);
        foreach (var state in changing)
        {
            var reconciliation = first[state.TableKey];
            var model = models[state.TableKey];
            if (
                model.ForeignKeyConstraints.Count > 0
                && !reconciliation.Blocked.Any(b => b.ElementType == DmSchemaElementType.Table)
            )
            {
                var second = await db.ReconcileTableAsync(
                        model,
                        DmReconcileElements.ForeignKeyConstraints,
                        applySafeAlterations: false,
                        applyDrops: false,
                        providerElementsFollow: true,
                        tx,
                        cancellationToken
                    )
                    .ConfigureAwait(false);
                await RecordReplacedAsync(
                        db,
                        tx,
                        ledger,
                        state,
                        [.. second.Renamed.Where(r => r.ElementType == DmSchemaElementType.ForeignKeyConstraint)],
                        [],
                        rows,
                        cancellationToken
                    )
                    .ConfigureAwait(false);

                reconciliation = Merge(reconciliation, second);
            }

            reconciliations[state.TableKey] = reconciliation;
        }

        var dropped = await DropAsync(db, tx, ledger, drops, changing, withElements, reconciliations, rows, cancellationToken).ConfigureAwait(false);

        // Views need the tables to be as they are declared. What a view used can be dropped only now.
        await objects.ApplyAfterTablesAsync(cancellationToken).ConfigureAwait(false);
        await objects.DropAsync(cancellationToken).ConfigureAwait(false);

        // Policies come last, because they can query any of the tables. Changes to them are always applied: a policy that
        // stays as it was, against the model, is a security problem.
        var releasedElsewhere = reconciliations.Values.SelectMany(r => r.ReleasedElsewhere).ToList();
        var sharedChanges = new List<DmProviderElementChange>(
            reconciliations.Values.SelectMany(r => r.ProviderElementChanges).Where(c => c.SharedElement is not null)
        );
        foreach (var state in changing)
        {
            var reconciliation = reconciliations[state.TableKey];
            if (reconciliation.Blocked.Any(b => b.ElementType == DmSchemaElementType.Table))
            {
                continue;
            }

            var methods = DatabaseMethodsProvider.GetMethods(db);
            var elementPlan = await methods
                .ApplyProviderElementsAsync(
                    db,
                    state.Model,
                    applyChanges: true,
                    applySharedChanges: true,
                    Options.ApplyDrops,
                    tx,
                    cancellationToken
                )
                .ConfigureAwait(false);
            await methods
                .RestoreProviderElementsAsync(db, reconciliation.ReleasedProviderElements, tx, cancellationToken)
                .ConfigureAwait(false);
            reconciliation = reconciliation.With(
                elementPlan,
                releasedElsewhere.Where(r => ReferenceEquals(r.Table, state.Model)).Select(r => r.Change),
                prepared.Where(p => ReferenceEquals(p.Table, state.Model)).Select(p => p.Change)
            );
            reconciliations[state.TableKey] = reconciliation;

            // The first table that declares a shared type changes it. The earlier models of the others are out of date too.
            await RecordReplacedAsync(
                    db,
                    tx,
                    ledger,
                    state,
                    [],
                    [],
                    rows,
                    cancellationToken,
                    [
                        .. reconciliation
                            .ProviderElementChanges.Concat(
                                sharedChanges.Where(c =>
                                    !reconciliation.ProviderElementChanges.Contains(c)
                                    && state.Model.ProviderElements.Exists(e => IsSameDeclaration(e, c.SharedElement!))
                                )
                            )
                            .Where(c => c.ChangeType != DmProviderElementChangeType.Created),
                    ],
                    otherChanges: GetNewSharedRenames(db, state, rows)
                )
                .ConfigureAwait(false);
        }

        // The tables that the loop above did not reach: their own model did not change, or they are blocked
        var applied = changing
            .Where(s => !reconciliations[s.TableKey].Blocked.Any(b => b.ElementType == DmSchemaElementType.Table))
            .Select(s => s.Model)
            .ToList();
        foreach (var table in releasedElsewhere.Select(r => r.Table).Distinct().Where(t => !applied.Contains(t)))
        {
            var elements = await DatabaseMethodsProvider
                .GetMethods(db)
                .ApplyProviderElementsAsync(
                    db,
                    table,
                    applyChanges: false,
                    applySharedChanges: false,
                    applyDrops: false,
                    tx,
                    cancellationToken
                )
                .ConfigureAwait(false);
            var key = states.First(s => ReferenceEquals(s.Model, table)).TableKey;
            reconciliations[key] = (
                reconciliations.GetValueOrDefault(key)
                ?? new DmTableReconciliationResult { SchemaName = table.SchemaName, TableName = table.TableName }
            ).With(elements, releasedElsewhere.Where(r => ReferenceEquals(r.Table, table)).Select(r => r.Change));
        }

        // Before anything is recorded: on MySQL nothing is rolled back, and a table already recorded would be skipped by
        // the next run, so a hook that failed after that would never get another chance.
        await RunHooksAsync(before: false, db, tx, changing, reconciliations, cancellationToken).ConfigureAwait(false);

        var results = new List<DmTableMigrationResult>();
        foreach (var state in states)
        {
            if (!state.NeedsReconcile)
            {
                results.Add(NotReconciled(state, reconciliations.GetValueOrDefault(state.TableKey)));
                continue;
            }

            var reconciliation = reconciliations[state.TableKey];

            // Drift does not stop a table being recorded: it is reported, never acted on, so checking it again on
            // every run would only reopen the gate for good. Anything blocked does, unless the server cannot hold
            // it at all, which no later run would change.
            var complete = reconciliation.Blocked.All(b => b.Unsupported);
            if (complete)
            {
                await RecordAsync(db, tx, ledger, state, rows, cancellationToken).ConfigureAwait(false);
            }
            else
            {
                await NotePendingAsync(db, tx, ledger, state, rows, cancellationToken).ConfigureAwait(false);
            }

            results.Add(
                new DmTableMigrationResult
                {
                    State = state,
                    Outcome = complete ? DmTableMigrationOutcome.Reconciled : DmTableMigrationOutcome.Pending,
                    Reconciliation = reconciliation,
                }
            );
        }

        return (results, dropped);
    }

    /// <summary>
    /// Records a reconciled table's fingerprint, and the renames reconciling it made.
    /// </summary>
    private async Task RecordAsync(
        IDbConnection db,
        IDbTransaction? tx,
        TableStateLedger ledger,
        DmTableState state,
        Dictionary<string, LedgerRow> rows,
        CancellationToken cancellationToken
    )
    {
        rows.TryGetValue(state.TableKey, out var row);
        var history = RenameHistory.Parse(row?.RenameHistory);

        // Kept even when this change replaced no names: a later rename or drop supersedes every model before it.
        if (RecordedModel(row) is { } recorded)
        {
            RenameHistory.AddModel(history, recorded);
        }

        // A forced run can record a model the history says was superseded. Recorded, it no longer is.
        RenameHistory.RemoveModel(history, state.Fingerprint);

        var serialized = RenameHistory.Serialize(history);
        await ledger
            .WriteAsync(
                db,
                tx,
                state.Model.TableName,
                state.TableKey,
                state.Fingerprint,
                serialized,
                exists: row is not null,
                Options.AppliedBy,
                cancellationToken
            )
            .ConfigureAwait(false);

        rows[state.TableKey] = new LedgerRow(state.TableKey, state.Fingerprint, serialized);
    }

    /// <summary>
    /// Notes the model of a table that is not recorded because something is blocked. The table keeps the model it records,
    /// so the next run tries again, but a later rename or drop supersedes this model as well.
    /// </summary>
    private async Task NotePendingAsync(
        IDbConnection db,
        IDbTransaction? tx,
        TableStateLedger ledger,
        DmTableState state,
        Dictionary<string, LedgerRow> rows,
        CancellationToken cancellationToken
    )
    {
        rows.TryGetValue(state.TableKey, out var row);
        if (string.Equals(row?.ModelHash, state.Fingerprint, StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        var modelHash = row?.ModelHash ?? PendingMark;
        var history = RenameHistory.Parse(row?.RenameHistory);
        if (!RenameHistory.AddModel(history, state.Fingerprint))
        {
            return;
        }

        var serialized = RenameHistory.Serialize(history);
        await ledger
            .WriteAsync(
                db,
                tx,
                state.Model.TableName,
                state.TableKey,
                modelHash,
                serialized,
                exists: row is not null,
                Options.AppliedBy,
                cancellationToken
            )
            .ConfigureAwait(false);

        rows[state.TableKey] = new LedgerRow(state.TableKey, modelHash, serialized);
    }

    /// <summary>
    /// Writes down the renames and drops a pass made, as soon as it made them: whether or not the table is recorded in this
    /// run, the model they replace is superseded from now on.
    /// </summary>
    /// <remarks>
    /// Written only when the table is recorded, renames and drops made in a run that leaves something blocked, or that fails
    /// later on MySQL, where they are not undone, would never be: the next run finds nothing left to do, and an
    /// instance of the previous version, still running during a deploy, would see a changed model and add the old
    /// names back.
    /// </remarks>
    private async Task RecordReplacedAsync(
        IDbConnection db,
        IDbTransaction? tx,
        TableStateLedger ledger,
        DmTableState state,
        IReadOnlyList<DmSchemaRename> renamed,
        IReadOnlyList<DmSchemaDrop> dropped,
        Dictionary<string, LedgerRow> rows,
        CancellationToken cancellationToken,
        IReadOnlyList<DmProviderElementChange>? elementChanges = null,
        IReadOnlyList<DmIndexReplacement>? replacedIndexes = null,
        IReadOnlyList<string>? otherChanges = null
    )
    {
        elementChanges ??= [];
        replacedIndexes ??= [];
        otherChanges ??= [];
        if (
            renamed.Count == 0
            && dropped.Count == 0
            && elementChanges.Count == 0
            && replacedIndexes.Count == 0
            && otherChanges.Count == 0
        )
        {
            return;
        }

        rows.TryGetValue(state.TableKey, out var row);
        var tableRename = renamed.FirstOrDefault(r => r.ElementType == DmSchemaElementType.Table);
        var oldKey = tableRename is null ? null : TableStateLedger.GetTableKey(db, state.Model.SchemaName, tableRename.OldName);
        var oldRow = oldKey is not null && rows.TryGetValue(oldKey, out var found) ? found : null;

        // The model these renames replace is the one last recorded, under the table's new name or its old one.
        var supersedes = RecordedModel(row ?? oldRow);
        if (string.Equals(supersedes, state.Fingerprint, StringComparison.OrdinalIgnoreCase))
        {
            supersedes = null;
        }

        var entry = new RenameHistoryEntry(
            supersedes,
            DateTime.UtcNow,
            [
                .. renamed.Select(r => $"renamed {r}"),
                .. dropped.Select(d => $"dropped {d}"),
                .. elementChanges.Select(c => c.ToString()),
                .. replacedIndexes.Select(r => $"replaced {r}"),
                .. otherChanges,
            ],
            renamed.Count > 0
            || replacedIndexes.Count > 0
            || otherChanges.Count > 0
            || elementChanges.Any(c => c.ChangeType != DmProviderElementChangeType.Dropped)
                ? null
                : [.. dropped.Select(d => d.Name), .. elementChanges.Select(c => c.Name)]
        );

        if (oldRow is not null)
        {
            // The old name's row is kept, not deleted, so that a model still using the old name -- the previous
            // version of the application, during a deploy -- is recognised as superseded instead of creating the
            // table again, empty, under its old name.
            var oldHistory = RenameHistory.Parse(oldRow.RenameHistory);
            oldHistory.Add(new RenameHistoryEntry(oldRow.ModelHash, entry.At, entry.Renames));
            var serializedOld = RenameHistory.Serialize(oldHistory);

            await ledger
                .WriteAsync(
                    db,
                    tx,
                    tableRename!.OldName,
                    oldRow.TableKey,
                    oldRow.ModelHash,
                    serializedOld,
                    exists: true,
                    Options.AppliedBy,
                    cancellationToken
                )
                .ConfigureAwait(false);

            rows[oldRow.TableKey] = new LedgerRow(oldRow.TableKey, oldRow.ModelHash, serializedOld);
        }

        // The table's own row keeps the model it records until the table is recorded again. Without a row there is
        // no model these renames replace under the new name.
        if (row is not null)
        {
            // A model that was pending is noted already. Its own renames do not supersede it.
            var history = RenameHistory.Parse(row.RenameHistory);
            RenameHistory.RemoveModel(history, state.Fingerprint);
            if (RenameHistory.IsCovered(history, entry))
            {
                return;
            }

            history.Add(entry);
            var serialized = RenameHistory.Serialize(history);
            await ledger
                .WriteAsync(
                    db,
                    tx,
                    state.Model.TableName,
                    state.TableKey,
                    row.ModelHash,
                    serialized,
                    exists: true,
                    Options.AppliedBy,
                    cancellationToken
                )
                .ConfigureAwait(false);

            rows[state.TableKey] = new LedgerRow(state.TableKey, row.ModelHash, serialized);
        }
    }

    // A run with another ledger, such as that of another schema, can have renamed a shared type already. Then this run renames
    // nothing, but the earlier models of its own ledger are out of date all the same. Each rename is written down once.
    private static List<string> GetNewSharedRenames(IDbConnection db, DmTableState state, Dictionary<string, LedgerRow> rows)
    {
        var provider = db.GetDbProviderType();
        List<string> renames =
        [
            .. state.Model.ProviderElements.Where(e => e.ProviderType == provider).SelectMany(e => e.GetSharedRenames()),
        ];
        if (renames.Count == 0)
        {
            return renames;
        }

        rows.TryGetValue(state.TableKey, out var row);
        var known = RenameHistory.Parse(row?.RenameHistory).SelectMany(e => e.Renames).ToHashSet(StringComparer.Ordinal);
        return renames.FindAll(r => !known.Contains(r));
    }

    private List<(DmTable Table, string Fingerprint)> ComputeFingerprints() =>
        [.. _tables.Select(t => (t, DmTableFingerprint.Compute(t)))];

    /// <summary>
    /// Returns the fingerprint a row records, or null when it says that the table is dropped or not complete yet.
    /// </summary>
    private static string? RecordedModel(LedgerRow? row) => row?.ModelHash is DroppedMark or PendingMark ? null : row?.ModelHash;

    private TableStateLedger CreateLedger() => new(Options.SchemaName, Options.TableStateTableName);

    private List<DmTableState> Classify(
        IDbConnection db,
        List<(DmTable Table, string Fingerprint)> fingerprints,
        Dictionary<string, LedgerRow> rows,
        bool force
    )
    {
        var states = new List<DmTableState>();
        var keys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var (table, fingerprint) in fingerprints)
        {
            var key = TableStateLedger.GetTableKey(db, table.SchemaName, table.TableName);
            if (!keys.Add(key))
            {
                throw new InvalidOperationException($"More than one registered model is for table '{key}'.");
            }

            rows.TryGetValue(key, out var row);
            var supersededBy = row is null
                ? null
                : RenameHistory.FindReplacement(
                    RenameHistory.Parse(row.RenameHistory),
                    fingerprint,
                    names => HasAnyOf(table, names)
                );

            var status =
                force ? DmTableStatus.Forced
                : supersededBy is not null ? DmTableStatus.Superseded
                : row is null || row.ModelHash == PendingMark ? DmTableStatus.NotRecorded
                : row.ModelHash.Equals(fingerprint, StringComparison.OrdinalIgnoreCase) ? DmTableStatus.Unchanged
                : DmTableStatus.ModelChanged;

            states.Add(
                new DmTableState
                {
                    Model = table,
                    TableKey = key,
                    Fingerprint = fingerprint,
                    RecordedFingerprint = row?.ModelHash == PendingMark ? null : row?.ModelHash,
                    Status = status,
                    SupersededBy = supersededBy is null ? null : string.Join("; ", supersededBy.Renames),
                }
            );
        }

        return states;
    }

    private DmMigrationResult Finish(DmMigrationResult result)
    {
        foreach (var table in result.Tables)
        {
            var key = table.State.TableKey;
            switch (table.Outcome)
            {
                case DmTableMigrationOutcome.Unchanged:
                    var recreated = table.Reconciliation?.ProviderElementChanges ?? [];
                    Emit(
                        DmMigrationEventKind.TableUnchanged,
                        recreated.Count > 0 ? DmMigrationEventLevel.Information : DmMigrationEventLevel.Debug,
                        recreated.Count > 0
                            ? $"Table {key} is unchanged. Another table's column changed, so these were created again from the model: "
                                + $"{string.Join(", ", recreated.Select(c => $"{c.Kind} {c.Name}"))}."
                            : $"Table {key} is unchanged.",
                        key
                    );
                    break;

                case DmTableMigrationOutcome.Superseded:
                    Emit(
                        DmMigrationEventKind.TableSuperseded,
                        DmMigrationEventLevel.Warning,
                        $"Table {key} was not reconciled: a newer model replaced this one ({table.State.SupersededBy}). This is "
                            + "expected while an older version of the application is still running.",
                        key
                    );
                    break;

                case DmTableMigrationOutcome.Reconciled:
                    Emit(
                        DmMigrationEventKind.TableReconciled,
                        DmMigrationEventLevel.Information,
                        $"Reconciled table {key} ({table.State.Status}): {Describe(table.Reconciliation!)}.",
                        key
                    );
                    break;

                case DmTableMigrationOutcome.Pending:
                    Emit(
                        DmMigrationEventKind.TablePending,
                        DmMigrationEventLevel.Warning,
                        $"Table {key} is reconciled again on the next run, because "
                            + string.Join("; ", table.Reconciliation!.Blocked.Select(b => b.ToString()))
                            + ".",
                        key
                    );
                    break;
            }

            LogUnsupportedIndexes(key, table);
        }

        foreach (var drop in result.TableDrops)
        {
            if (drop.Blocked is not null)
            {
                Emit(
                    DmMigrationEventKind.TableDropPending,
                    DmMigrationEventLevel.Warning,
                    $"Table {drop.TableKey} could not be dropped, and is tried again on the next run: {drop.Blocked}.",
                    drop.TableKey
                );
            }
            else if (drop.Dropped)
            {
                Emit(
                    DmMigrationEventKind.TableDropped,
                    DmMigrationEventLevel.Information,
                    $"Dropped table {drop.TableKey}.",
                    drop.TableKey
                );
            }
        }

        LogObjects(result);

        Emit(
            DmMigrationEventKind.Completed,
            DmMigrationEventLevel.Information,
            $"Migration finished: {result.Reconciled.Count} reconciled, {result.Pending.Count} pending, "
                + $"{result.Superseded.Count} superseded, "
                + $"{result.Tables.Count(t => t.Outcome == DmTableMigrationOutcome.Unchanged)} unchanged."
                + (
                    result.Objects.Count == 0
                        ? string.Empty
                        : $" Sequences, functions and views: {string.Join(", ", result.Objects.GroupBy(o => o.Outcome).Select(g => $"{g.Count()} {g.Key.ToString().ToLowerInvariant()}"))}."
                )
        );

        if (Options.ThrowOnBlocked && !result.IsComplete)
        {
            throw new DmMigrationException(
                "The database refused a part of these: " + string.Join(", ", result.Pending.Select(t => t.State.TableKey)
                        .Concat(result.TableDrops.Where(d => d.Blocked is not null).Select(d => d.TableKey))
                        .Concat(result.Objects.Where(o => o.Outcome == DmObjectMigrationOutcome.Pending).Select(o => o.State.ObjectKey))
                        .Concat(result.ObjectDrops.Where(d => d.Blocked is not null).Select(d => d.ObjectKey))),
                result
            );
        }

        return result;
    }

    private void LogUnsupportedIndexes(string key, DmTableMigrationResult table)
    {
        if (!Options.LogUnsupportedIndexes || table.Reconciliation is not { } reconciliation)
        {
            return;
        }

        foreach (var index in reconciliation.ReducedIndexes)
        {
            Emit(
                DmMigrationEventKind.IndexNotSupported,
                DmMigrationEventLevel.Information,
                $"Index {index.Name} on {key} is {index.Note}.",
                key
            );
        }

        foreach (
            var index in reconciliation.Blocked.Where(b => b.Unsupported && b.ElementType == DmSchemaElementType.Index)
        )
        {
            Emit(
                DmMigrationEventKind.IndexNotSupported,
                DmMigrationEventLevel.Warning,
                $"Index {index.Name} on {key} was not created, because {index.Note}.",
                key
            );
        }
    }

    private void Emit(
        DmMigrationEventKind kind,
        DmMigrationEventLevel level,
        string message,
        string? tableKey = null
    ) => Options.Log?.Invoke(new DmMigrationEvent(kind, level, message, tableKey));
}

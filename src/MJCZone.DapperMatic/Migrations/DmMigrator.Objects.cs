using System.Data;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using MJCZone.DapperMatic.DataAnnotations;
using MJCZone.DapperMatic.Interfaces;
using MJCZone.DapperMatic.Migrations.Internal;
using MJCZone.DapperMatic.Models;
using MJCZone.DapperMatic.Providers;

namespace MJCZone.DapperMatic.Migrations;

/// <summary>
/// Sequences, functions and views: what is registered beside tables.
/// </summary>
public sealed partial class DmMigrator
{
    private readonly List<MigratedObject> _objects = [];

    private readonly List<ObjectDrop> _objectDrops = [];

    private delegate Task<bool> DropObject(
        IDatabaseMethods methods,
        IDbConnection db,
        string? schemaName,
        string objectName,
        IDbTransaction? tx,
        CancellationToken cancellationToken
    );

    /// <summary>
    /// Registers the sequence that a class describes with <see cref="DmSequenceAttribute"/>. The run creates it, and changes it when the
    /// class changes. What is not registered stays as it is.
    /// </summary>
    /// <typeparam name="T">The class.</typeparam>
    /// <returns>This migrator.</returns>
    public DmMigrator AddSequence<T>() => AddSequence(typeof(T));

    /// <summary>
    /// Registers the sequence that a class describes with <see cref="DmSequenceAttribute"/>.
    /// </summary>
    /// <param name="type">The class.</param>
    /// <returns>This migrator.</returns>
    public DmMigrator AddSequence(Type type) => AddObject(new MigratedSequence(DmSequenceFactory.GetRequiredSequence(type), type));

    /// <summary>
    /// Registers a sequence.
    /// </summary>
    /// <param name="sequence">The sequence.</param>
    /// <returns>This migrator.</returns>
    public DmMigrator AddSequence(DmSequence sequence)
    {
        ArgumentNullException.ThrowIfNull(sequence);
        return AddObject(new MigratedSequence(sequence, null));
    }

    /// <summary>
    /// Registers the view that a class describes with <see cref="DmViewAttribute"/>. The run creates it, and changes it when the
    /// class changes. What is not registered stays as it is.
    /// </summary>
    /// <typeparam name="T">The class.</typeparam>
    /// <returns>This migrator.</returns>
    public DmMigrator AddView<T>() => AddView(typeof(T));

    /// <summary>
    /// Registers the view that a class describes with <see cref="DmViewAttribute"/>.
    /// </summary>
    /// <param name="type">The class.</param>
    /// <returns>This migrator.</returns>
    public DmMigrator AddView(Type type) => AddObject(new MigratedView(DmViewFactory.GetRequiredView(type), type));

    /// <summary>
    /// Registers a view.
    /// </summary>
    /// <param name="view">The view.</param>
    /// <returns>This migrator.</returns>
    public DmMigrator AddView(DmView view)
    {
        ArgumentNullException.ThrowIfNull(view);
        return AddObject(new MigratedView(view, null));
    }

    /// <summary>
    /// Registers the functions that a class describes, such as with <c>[DmPostgreSqlFunction]</c>. The run creates them, and changes them
    /// when the class changes. Those for another kind of database are ignored.
    /// </summary>
    /// <typeparam name="T">The class.</typeparam>
    /// <returns>This migrator.</returns>
    public DmMigrator AddFunction<T>() => AddFunction(typeof(T));

    /// <summary>
    /// Registers the functions that a class describes, such as with <c>[DmPostgreSqlFunction]</c>.
    /// </summary>
    /// <param name="type">The class.</param>
    /// <returns>This migrator.</returns>
    public DmMigrator AddFunction(Type type)
    {
        var functions = DmProviderFunctionFactory.GetFunctions(type);
        if (functions.Count == 0)
        {
            throw new InvalidOperationException($"Type '{type.Name}' describes no function, such as with [DmPostgreSqlFunction].");
        }

        foreach (var function in functions)
        {
            Register(function, type);
        }

        return this;
    }

    /// <summary>
    /// Registers a function.
    /// </summary>
    /// <param name="function">The function. Other kinds of databases ignore it.</param>
    /// <returns>This migrator.</returns>
    public DmMigrator AddFunction(DmProviderFunction function)
    {
        ArgumentNullException.ThrowIfNull(function);
        Register(function, null);
        return this;
    }

    /// <summary>
    /// Registers every sequence, function and view that the classes of an assembly describe with attributes. For tables, use
    /// <see cref="AddTablesFromAssembly"/>.
    /// </summary>
    /// <param name="assembly">The assembly.</param>
    /// <param name="predicate">Which of those classes to register. Null registers them all.</param>
    /// <returns>This migrator.</returns>
    public DmMigrator AddObjectsFromAssembly(Assembly assembly, Func<Type, bool>? predicate = null)
    {
        ArgumentNullException.ThrowIfNull(assembly);
        foreach (
            var type in assembly
                .GetTypes()
                .Where(t => t.IsClass && (predicate is null || predicate(t)))
                .OrderBy(t => t.FullName, StringComparer.Ordinal)
        )
        {
            if (DmSequenceFactory.GetSequence(type) is not null)
            {
                AddSequence(type);
            }

            if (DmProviderFunctionFactory.GetFunctions(type).Count > 0)
            {
                AddFunction(type);
            }

            if (DmViewFactory.GetView(type) is not null)
            {
                AddView(type);
            }

            if (type.GetCustomAttribute<DmProviderObjectAttribute>() is { } attribute)
            {
                AddProviderObject(attribute.ToObject(type), type);
            }
        }

        return this;
    }

    /// <summary>
    /// Declares a sequence that the application no longer has. The next run drops it, if it exists.
    /// </summary>
    /// <param name="sequenceName">The sequence, in the default schema. <see cref="MigrateSchemasAsync"/> drops it from every schema in its
    /// list.</param>
    /// <returns>This migrator.</returns>
    /// <remarks>
    /// It is dropped once: one that is created under the same name later is left alone. While something else still uses it, the next run
    /// tries again. See <see cref="DmMigrationOptions.ApplyDrops"/>.
    /// </remarks>
    public DmMigrator DropSequence(string sequenceName) => DropSequence(null, sequenceName);

    /// <summary>
    /// Declares a sequence that the application no longer has. The next run drops it, if it exists.
    /// </summary>
    /// <param name="schemaName">The schema of the sequence, or null for the default one.</param>
    /// <param name="sequenceName">The sequence.</param>
    /// <returns>This migrator.</returns>
    /// <remarks>See <see cref="DropSequence(string)"/>.</remarks>
    public DmMigrator DropSequence(string? schemaName, string sequenceName) =>
        AddObjectDrop("sequence", schemaName, sequenceName, null, (methods, db, schema, name, tx, token) => methods.DropSequenceIfExistsAsync(db, schema, name, tx, token));

    /// <summary>
    /// Declares a function that the application no longer has. The next run drops it, if it exists.
    /// </summary>
    /// <param name="functionName">The function, in the default schema. <see cref="MigrateSchemasAsync"/> drops it from every schema in its
    /// list.</param>
    /// <returns>This migrator.</returns>
    /// <remarks>
    /// It is dropped once: one that is created under the same name later is left alone. While something else still uses it, the next run
    /// tries again. See <see cref="DmMigrationOptions.ApplyDrops"/>. On
    /// PostgreSQL, add the types of the parameters when several functions have the name, such as <c>total(integer)</c>.
    /// </remarks>
    public DmMigrator DropFunction(string functionName) => DropFunction(null, functionName);

    /// <summary>
    /// Declares a function that the application no longer has. The next run drops it, if it exists.
    /// </summary>
    /// <param name="schemaName">The schema of the function, or null for the default one.</param>
    /// <param name="functionName">The function.</param>
    /// <returns>This migrator.</returns>
    /// <remarks>See <see cref="DropFunction(string)"/>.</remarks>
    public DmMigrator DropFunction(string? schemaName, string functionName) =>
        AddObjectDrop("function", schemaName, functionName, null, (methods, db, schema, name, tx, token) => methods.DropFunctionIfExistsAsync(db, schema, name, tx, token));

    /// <summary>
    /// Declares a view that the application no longer has. The next run drops it, if it exists.
    /// </summary>
    /// <param name="viewName">The view, in the default schema. <see cref="MigrateSchemasAsync"/> drops it from every schema in its
    /// list.</param>
    /// <returns>This migrator.</returns>
    /// <remarks>
    /// It is dropped once: one that is created under the same name later is left alone. While something else still uses it, the next run
    /// tries again. See <see cref="DmMigrationOptions.ApplyDrops"/>.
    /// </remarks>
    public DmMigrator DropView(string viewName) => DropView(null, viewName);

    /// <summary>
    /// Declares a view that the application no longer has. The next run drops it, if it exists.
    /// </summary>
    /// <param name="schemaName">The schema of the view, or null for the default one.</param>
    /// <param name="viewName">The view.</param>
    /// <returns>This migrator.</returns>
    /// <remarks>See <see cref="DropView(string)"/>.</remarks>
    public DmMigrator DropView(string? schemaName, string viewName) =>
        AddObjectDrop("view", schemaName, viewName, null, (methods, db, schema, name, tx, token) => methods.DropViewIfExistsAsync(db, schema, name, tx, token));

    /// <summary>
    /// Registers something that only one database has.
    /// </summary>
    /// <param name="providerObject">The model.</param>
    /// <param name="modelType">The class that describes it, or null.</param>
    /// <returns>This migrator.</returns>
    internal DmMigrator AddProviderObject(DmProviderObject providerObject, Type? modelType) =>
        AddObject(new MigratedProviderObject(providerObject, modelType));

    /// <summary>
    /// Declares something that only one database has as dropped.
    /// </summary>
    /// <param name="providerType">The database. The others ignore it.</param>
    /// <param name="kind">What it is.</param>
    /// <param name="schemaName">Its schema, or null for the default one.</param>
    /// <param name="objectName">Its name.</param>
    /// <returns>This migrator.</returns>
    internal DmMigrator DropProviderObject(DbProviderType providerType, string kind, string? schemaName, string objectName) =>
        AddObjectDrop(
            kind,
            schemaName,
            objectName,
            providerType,
            (methods, db, schema, name, tx, token) => methods.DropProviderObjectIfExistsAsync(db, kind, schema, name, tx, token)
        );

    private static string GetObjectKey(IDbConnection db, string kind, string? schemaName, string objectName)
    {
        // The types of a function's parameters are not part of its name
        var parenthesis = objectName.IndexOf('(', StringComparison.Ordinal);
        var name = parenthesis < 0 ? objectName : objectName[..parenthesis].Trim();
        var types = parenthesis < 0 ? string.Empty : objectName[parenthesis..].Replace(" ", string.Empty, StringComparison.Ordinal);
        var key = $"{kind.Replace(' ', '_')}:{TableStateLedger.GetTableKey(db, schemaName, name)}{types.ToLowerInvariant()}";

        // The ledger has room for 300 characters, and many parameters need more
        return key.Length <= 300 ? key : key[..235] + '-' + Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(key)));
    }

    private DmMigrator AddObject(MigratedObject item)
    {
        if (_objects.Exists(o => o.Kind == item.Kind && Same(o.SchemaName ?? string.Empty, item.SchemaName ?? string.Empty) && Same(o.Name, item.Name)))
        {
            throw new ArgumentException($"A {item.Kind} '{item.Name}' is registered already.", nameof(item));
        }

        _objects.Add(item);
        return this;
    }

    private void Register(DmProviderFunction function, Type? type)
    {
        var item = _objects
            .OfType<MigratedFunctions>()
            .FirstOrDefault(o =>
                o.IsFor(function.ProviderType)
                && Same(o.SchemaName ?? string.Empty, function.SchemaName ?? string.Empty)
                && Same(o.Name, function.FunctionName)
            );
        if (item is null)
        {
            _objects.Add(new MigratedFunctions([function], type));
        }
        else if (!item.TryAdd(function))
        {
            throw new ArgumentException($"A function '{function.FunctionName}' is registered already.", nameof(function));
        }
    }

    private DmMigrator AddObjectDrop(string kind, string? schemaName, string name, DbProviderType? providerType, DropObject drop)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        _objectDrops.Add(new ObjectDrop(kind, schemaName, name.Trim(), providerType, drop));
        return this;
    }

    private List<(MigratedObject Item, DmObjectState State)> ClassifyObjects(IDbConnection db, Dictionary<string, LedgerRow> rows, bool force)
    {
        var provider = db.GetDbProviderType();
        var states = new List<(MigratedObject Item, DmObjectState State)>();
        var keys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var item in _objects.Where(o => o.IsFor(provider)))
        {
            var key = GetObjectKey(db, item.Kind, item.SchemaName, item.Name);
            if (!keys.Add(key))
            {
                throw new InvalidOperationException($"'{key}' is registered more than once.");
            }

            var fingerprint = item.GetFingerprint(provider);
            rows.TryGetValue(key, out var row);
            var supersededBy = RenameHistory.FindReplacement(RenameHistory.Parse(row?.RenameHistory), fingerprint, _ => true);
            states.Add(
                (
                    item,
                    new DmObjectState
                    {
                        Kind = item.Kind,
                        ObjectKey = key,
                        ModelType = item.ModelType,
                        Fingerprint = fingerprint,
                        RecordedFingerprint = row?.ModelHash == PendingMark ? null : row?.ModelHash,
                        Status =
                            force ? DmTableStatus.Forced
                            : supersededBy is not null ? DmTableStatus.Superseded
                            : row is null || row.ModelHash == PendingMark ? DmTableStatus.NotRecorded
                            : row.ModelHash.Equals(fingerprint, StringComparison.OrdinalIgnoreCase) ? DmTableStatus.Unchanged
                            : DmTableStatus.ModelChanged,
                        SupersededBy = supersededBy is null ? null : string.Join("; ", supersededBy.Renames),
                    }
                )
            );
        }

        return states;
    }

    // What is declared as dropped and has not been dropped yet. A contradiction is refused whatever the ledger says.
    private List<(string Key, ObjectDrop Drop)> PendingObjectDrops(IDbConnection db, Dictionary<string, LedgerRow> rows)
    {
        var provider = db.GetDbProviderType();
        var registered = _objects
            .Where(o => o.IsFor(provider))
            .SelectMany(o => o.PreviousNames.Prepend(o.Name).Select(n => GetObjectKey(db, o.Kind, o.SchemaName, n)))
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        var pending = new Dictionary<string, ObjectDrop>(StringComparer.OrdinalIgnoreCase);
        foreach (var drop in _objectDrops.Where(d => d.ProviderType is null || d.ProviderType == provider))
        {
            var key = GetObjectKey(db, drop.Kind, drop.SchemaName, drop.Name);
            if (registered.Contains(key))
            {
                throw new InvalidOperationException($"'{key}' is declared as dropped, but it is registered too, or it is a previous name of what is registered.");
            }

            // Dropped once, it can have been registered again since, by a newer version of the application
            if (Options.ApplyDrops && !(rows.TryGetValue(key, out var row) && WasDropped(row, drop.Kind)))
            {
                pending[key] = drop;
            }
        }

        return [.. pending.Select(p => (p.Key, p.Value))];
    }

    private static bool WasDropped(LedgerRow row, string kind) =>
        row.ModelHash == DroppedMark
        || RenameHistory
            .Parse(row.RenameHistory)
            .Exists(e => e.Renames.Any(r => r.StartsWith($"dropped {kind} '", StringComparison.Ordinal)));

    private void LogObjects(DmMigrationResult result)
    {
        foreach (var item in result.Objects)
        {
            var key = item.State.ObjectKey;
            var (kind, level, message) = item.Outcome switch
            {
                DmObjectMigrationOutcome.Unchanged => (DmMigrationEventKind.ObjectUnchanged, DmMigrationEventLevel.Debug, $"{key} is unchanged."),
                DmObjectMigrationOutcome.Superseded => (
                    DmMigrationEventKind.ObjectSuperseded,
                    DmMigrationEventLevel.Warning,
                    $"{key} was not changed: a newer declaration replaced this one ({item.State.SupersededBy}). This is expected while an "
                        + "older version of the application is still running."
                ),
                DmObjectMigrationOutcome.Pending => (
                    DmMigrationEventKind.ObjectPending,
                    DmMigrationEventLevel.Warning,
                    $"{key} is tried again on the next run, because the database refused it: {item.Blocked}"
                ),
                DmObjectMigrationOutcome.NotSupported => (
                    DmMigrationEventKind.ObjectNotSupported,
                    DmMigrationEventLevel.Warning,
                    $"{key} was not created, because this database has no such thing."
                ),
                DmObjectMigrationOutcome.Recreated => (
                    DmMigrationEventKind.ObjectApplied,
                    DmMigrationEventLevel.Information,
                    $"Created {key} again, because something that it uses changed."
                ),
                _ => (DmMigrationEventKind.ObjectApplied, DmMigrationEventLevel.Information, $"{item.Outcome} {key}."),
            };
            Emit(kind, level, message, key);
        }

        foreach (var drop in result.ObjectDrops.Where(d => d.Dropped || d.Blocked is not null))
        {
            Emit(
                drop.Dropped ? DmMigrationEventKind.ObjectDropped : DmMigrationEventKind.ObjectDropPending,
                drop.Dropped ? DmMigrationEventLevel.Information : DmMigrationEventLevel.Warning,
                drop.Dropped
                    ? $"Dropped {drop.ObjectKey}."
                    : $"{drop.ObjectKey} could not be dropped, and is tried again on the next run: {drop.Blocked}",
                drop.ObjectKey
            );
        }
    }

    /// <summary>
    /// The part of one run that is about sequences, functions and views.
    /// </summary>
    private sealed class ObjectRun(
        DmMigrator migrator,
        IDbConnection db,
        IDbTransaction? tx,
        TableStateLedger ledger,
        Dictionary<string, LedgerRow> rows,
        bool force
    )
    {
        private readonly IDatabaseMethods _methods = DatabaseMethodsProvider.GetMethods(db);

        private readonly List<(MigratedObject Item, DmObjectState State)> _states = migrator.ClassifyObjects(db, rows, force);

        private readonly List<(string Key, ObjectDrop Drop)> _drops = migrator.PendingObjectDrops(db, rows);

        // What still has to be created or changed, in the order registered
        private readonly HashSet<string> _pending = new(StringComparer.OrdinalIgnoreCase);

        private readonly Dictionary<string, DmObjectMigrationOutcome> _outcomes = new(StringComparer.OrdinalIgnoreCase);

        private readonly Dictionary<string, string> _refusals = new(StringComparer.OrdinalIgnoreCase);

        private readonly Dictionary<string, DmReleasedView> _released = new(StringComparer.OrdinalIgnoreCase);

        private readonly Dictionary<string, DmObjectDropResult> _dropResults = new(StringComparer.OrdinalIgnoreCase);

        /// <summary>
        /// Drops what is declared as dropped, except what something else still uses.
        /// </summary>
        /// <param name="cancellationToken">The cancellation token.</param>
        /// <returns>A task.</returns>
        public async Task DropAsync(CancellationToken cancellationToken)
        {
            // The second time, functions exist that did not exist before
            foreach (var (key, drop) in _drops)
            {
                await RequireNotRegisteredAsync(key, drop, cancellationToken).ConfigureAwait(false);
            }

            // Dropping one thing can free another, in any order
            var progress = true;
            while (progress)
            {
                progress = false;
                foreach (var (key, drop) in _drops.Where(d => _dropResults.GetValueOrDefault(d.Key) is null or { Blocked: not null }).ToList())
                {
                    var dropped = false;
                    var refusal = await _methods
                        .TryChangeAsync(
                            db,
                            async () => dropped = await drop.Run(_methods, db, drop.SchemaName, drop.Name, tx, cancellationToken).ConfigureAwait(false),
                            tx,
                            cancellationToken
                        )
                        .ConfigureAwait(false);
                    progress |= dropped && refusal is null;
                    _dropResults[key] = new DmObjectDropResult { ObjectKey = key, Dropped = dropped && refusal is null, Blocked = refusal };
                }
            }
        }

        /// <summary>
        /// Creates and changes the sequences and functions, which tables can use. A function that uses a table that does not exist yet
        /// is tried again after the tables.
        /// </summary>
        /// <param name="cancellationToken">The cancellation token.</param>
        /// <returns>A task.</returns>
        public Task ApplyBeforeTablesAsync(CancellationToken cancellationToken)
        {
            _pending.UnionWith(_states.Where(s => s.State.NeedsApply).Select(s => s.State.ObjectKey));
            return ApplyAsync(o => o.ComesBeforeTables, cancellationToken);
        }

        /// <summary>
        /// Creates and changes everything else, and creates the views again that stepped aside.
        /// </summary>
        /// <param name="cancellationToken">The cancellation token.</param>
        /// <returns>A task.</returns>
        /// <exception cref="InvalidOperationException">A view that stepped aside cannot be created again.</exception>
        public async Task ApplyAfterTablesAsync(CancellationToken cancellationToken)
        {
            await ApplyAsync(_ => true, cancellationToken).ConfigureAwait(false);
            if (_released.Keys.FirstOrDefault(_pending.Contains) is { } key)
            {
                throw new InvalidOperationException(
                    $"'{key}' was dropped, because something that it uses changed, and cannot be created again: {_refusals[key]}"
                );
            }
        }

        /// <summary>
        /// Drops the registered views that would stop a change of a table. They are created again after the tables.
        /// </summary>
        /// <param name="models">The models that are about to be reconciled.</param>
        /// <param name="drops">The tables that are about to be dropped.</param>
        /// <param name="cancellationToken">The cancellation token.</param>
        /// <returns>A task.</returns>
        public async Task ReleaseViewsAsync(IEnumerable<DmTable> models, IEnumerable<TableDrop> drops, CancellationToken cancellationToken)
        {
            if (!_methods.RefusesChangesUnderViews || !GetViews().Any())
            {
                return;
            }

            foreach (var drop in drops)
            {
                Note(await ReleaseAsync(drop.SchemaName, drop.TableName, null, cancellationToken).ConfigureAwait(false));
            }

            var options = migrator.Options;
            foreach (var model in models)
            {
                var plan = await db.GetTableReconciliationPlanAsync(
                        model,
                        DmReconcileElements.All,
                        options.ApplySafeAlterations,
                        options.ApplyDrops,
                        replaceIndexes: false,
                        options.UpdateGeneratedColumns,
                        options.UpdateCollations,
                        updateComments: false,
                        tx,
                        cancellationToken
                    )
                    .ConfigureAwait(false);
                var oldNames = plan
                    .Renames.Where(r => r.ElementType == DmSchemaElementType.Column)
                    .ToDictionary(r => r.NewName, r => r.OldName, StringComparer.OrdinalIgnoreCase);
                List<string> columns =
                [
                    .. plan
                        .Alterations.Where(_methods.NeedsRelease)
                        .Select(a => a.ColumnName)
                        .Concat(plan.GeneratedColumnUpdates.Select(u => u.ColumnName))
                        .Concat(plan.CollationUpdates.Select(u => u.ColumnName))
                        .Concat(plan.Drops.Where(d => d.ElementType == DmSchemaElementType.Column).Select(d => d.Name))
                        .Select(c => oldNames.GetValueOrDefault(c, c)),
                ];
                if (columns.Count > 0)
                {
                    var name = plan.Renames.FirstOrDefault(r => r.ElementType == DmSchemaElementType.Table)?.OldName ?? model.TableName;
                    Note(await ReleaseAsync(model.SchemaName, name, columns, cancellationToken).ConfigureAwait(false));
                }
            }
        }

        /// <summary>
        /// Writes down what was done.
        /// </summary>
        /// <param name="cancellationToken">The cancellation token.</param>
        /// <returns>The results.</returns>
        public async Task<(List<DmObjectMigrationResult> Objects, List<DmObjectDropResult> Drops)> RecordAsync(CancellationToken cancellationToken)
        {
            foreach (var (key, drop) in _drops.Where(d => _dropResults[d.Key].Blocked is null))
            {
                await WriteAsync(key, drop.Name, DroppedMark, $"dropped {drop.Kind} '{drop.Name}'", cancellationToken).ConfigureAwait(false);
            }

            var results = new List<DmObjectMigrationResult>();
            foreach (var (item, state) in _states)
            {
                var isPending = _pending.Contains(state.ObjectKey);
                if (state.NeedsApply)
                {
                    await (
                        isPending
                            ? NotePendingAsync(state, item.Name, cancellationToken)
                            : WriteAsync(state.ObjectKey, item.Name, state.Fingerprint, $"changed {state.Kind} '{item.Name}'", cancellationToken)
                    ).ConfigureAwait(false);
                }

                results.Add(
                    new DmObjectMigrationResult
                    {
                        State = state,
                        Outcome =
                            isPending ? DmObjectMigrationOutcome.Pending
                            : state.Status == DmTableStatus.Superseded ? DmObjectMigrationOutcome.Superseded
                            : _released.ContainsKey(state.ObjectKey)
                                ? state.NeedsApply
                                    ? DmObjectMigrationOutcome.Updated
                                    : DmObjectMigrationOutcome.Recreated
                            : _outcomes.GetValueOrDefault(state.ObjectKey, DmObjectMigrationOutcome.Unchanged),
                        Blocked = isPending ? _refusals.GetValueOrDefault(state.ObjectKey) : null,
                    }
                );
            }

            return (results, [.. _drops.Select(d => _dropResults[d.Key])]);
        }

        // Those of a declaration that a newer one replaced are not this run's to create again
        private IEnumerable<(MigratedObject Item, DmObjectState State)> GetViews() =>
            _states.Where(s => s.Item.CanStepAside && s.State.Status != DmTableStatus.Superseded);

        private async Task<IReadOnlyList<DmReleasedView>> ReleaseAsync(
            string? schemaName,
            string relationName,
            IReadOnlyCollection<string>? columnNames,
            CancellationToken cancellationToken
        ) =>
            await _methods
                .ReleaseViewsAsync(
                    db,
                    schemaName,
                    relationName,
                    columnNames,
                    [
                        .. GetViews().Select(v => (v.Item.SchemaName, v.Item.Name)),
                        // Those that are declared as dropped can go now
                        .. GetViewDrops().Select(d => (d.Drop.SchemaName, d.Drop.Name)),
                    ],
                    tx,
                    cancellationToken
                )
                .ConfigureAwait(false);

        private IEnumerable<(string Key, ObjectDrop Drop)> GetViewDrops() =>
            _drops.Where(d => d.Drop.Kind.EndsWith("view", StringComparison.Ordinal) && _dropResults.GetValueOrDefault(d.Key) is not { Dropped: true });

        private void Note(IReadOnlyList<DmReleasedView> released)
        {
            foreach (var view in released)
            {
                var name = TableStateLedger.GetTableKey(db, view.SchemaName, view.ViewName);
                if (
                    GetViews().FirstOrDefault(v => TableStateLedger.GetTableKey(db, v.Item.SchemaName, v.Item.Name) == name).State is { } state
                )
                {
                    _released[state.ObjectKey] = view;
                    _pending.Add(state.ObjectKey);
                }
                else
                {
                    var key = GetViewDrops().First(d => TableStateLedger.GetTableKey(db, d.Drop.SchemaName, d.Drop.Name) == name).Key;
                    _dropResults[key] = new DmObjectDropResult { ObjectKey = key, Dropped = true };
                }
            }
        }

        // One can use another, in any order, so what was refused is tried again for as long as something else succeeds
        private async Task ApplyAsync(Func<MigratedObject, bool> filter, CancellationToken cancellationToken)
        {
            var progress = true;
            while (progress)
            {
                progress = false;
                foreach (var (item, state) in _states.Where(s => filter(s.Item)))
                {
                    if (_pending.Contains(state.ObjectKey))
                    {
                        progress |= await TryApplyAsync(item, state, cancellationToken).ConfigureAwait(false);
                    }
                }
            }
        }

        private async Task<bool> TryApplyAsync(MigratedObject item, DmObjectState state, CancellationToken cancellationToken)
        {
            var key = state.ObjectKey;
            var refusal = await _methods.TryChangeAsync(db, ChangeAsync, tx, cancellationToken).ConfigureAwait(false);
            if (refusal is not null && item.CanStepAside && _methods.RefusesChangesUnderViews)
            {
                // Other views that use this one can have stopped the change. When that was not it, they stay as they are.
                IReadOnlyList<DmReleasedView> released = [];
                var again = await _methods
                    .TryChangeAsync(
                        db,
                        async () =>
                        {
                            released = await ReleaseAsync(item.SchemaName, item.Name, null, cancellationToken).ConfigureAwait(false);
                            if (released.Count > 0)
                            {
                                await ChangeAsync().ConfigureAwait(false);
                            }
                        },
                        tx,
                        cancellationToken
                    )
                    .ConfigureAwait(false);
                if (again is null && released.Count > 0)
                {
                    Note(released);
                    refusal = null;
                }
            }

            if (refusal is not null)
            {
                _refusals[key] = refusal;
                return false;
            }

            _pending.Remove(key);
            return true;

            async Task ChangeAsync()
            {
                _outcomes[key] = await item.ApplyAsync(_methods, db, tx, cancellationToken).ConfigureAwait(false);
                if (_released.TryGetValue(key, out var view))
                {
                    await _methods.RestoreViewAsync(db, view, tx, cancellationToken).ConfigureAwait(false);
                }
            }
        }

        /// <summary>
        /// Refuses to drop a function that is registered with other words for the same parameters, such as <c>int</c> and <c>integer</c>.
        /// </summary>
        private async Task RequireNotRegisteredAsync(string key, ObjectDrop drop, CancellationToken cancellationToken)
        {
            var name = GetObjectKey(db, drop.Kind, drop.SchemaName, drop.Name.Split('(')[0].Trim());
            foreach (var functions in _states.Where(s => Same(s.State.ObjectKey, name)).Select(s => s.Item).OfType<MigratedFunctions>())
            {
                if (await functions.HasAsync(_methods, db, drop.Name, tx, cancellationToken).ConfigureAwait(false))
                {
                    throw new InvalidOperationException($"'{key}' is declared as dropped, but it is registered too.");
                }
            }
        }

        // What was recorded before is out of date from now on, so an older version of the application leaves this alone
        private async Task WriteAsync(string key, string name, string modelHash, string change, CancellationToken cancellationToken)
        {
            rows.TryGetValue(key, out var row);
            var history = RenameHistory.Parse(row?.RenameHistory);
            RenameHistory.RemoveModel(history, modelHash);
            if (row?.ModelHash != modelHash && (row is not null || modelHash == DroppedMark))
            {
                history.Add(new RenameHistoryEntry(RecordedModel(row), DateTime.UtcNow, [change]));
            }

            await WriteRowAsync(key, name, modelHash, history, cancellationToken).ConfigureAwait(false);
        }

        private async Task NotePendingAsync(DmObjectState state, string name, CancellationToken cancellationToken)
        {
            rows.TryGetValue(state.ObjectKey, out var row);
            var history = RenameHistory.Parse(row?.RenameHistory);
            if (row?.ModelHash != state.Fingerprint && RenameHistory.AddModel(history, state.Fingerprint))
            {
                await WriteRowAsync(state.ObjectKey, name, row?.ModelHash ?? PendingMark, history, cancellationToken).ConfigureAwait(false);
            }
        }

        private async Task WriteRowAsync(
            string key,
            string name,
            string modelHash,
            List<RenameHistoryEntry> history,
            CancellationToken cancellationToken
        )
        {
            var serialized = RenameHistory.Serialize(history);
            await ledger
                .WriteAsync(
                    db,
                    tx,
                    name.Length > 128 ? name[..128] : name,
                    key,
                    modelHash,
                    serialized,
                    exists: rows.ContainsKey(key),
                    migrator.Options.AppliedBy,
                    cancellationToken
                )
                .ConfigureAwait(false);
            rows[key] = new LedgerRow(key, modelHash, serialized);
        }
    }

    private sealed class ObjectDrop(string kind, string? schemaName, string name, DbProviderType? providerType, DropObject run)
    {
        public string Kind { get; } = kind;

        public string? SchemaName { get; } = schemaName;

        public string Name { get; } = name;

        public DbProviderType? ProviderType { get; } = providerType;

        public DropObject Run { get; } = run;
    }
}

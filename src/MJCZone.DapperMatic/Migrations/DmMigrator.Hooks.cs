using System.Data;
using MJCZone.DapperMatic.Models;

namespace MJCZone.DapperMatic.Migrations;

/// <summary>
/// Hooks: the application's own code, run before and after the migrator changes tables.
/// </summary>
public sealed partial class DmMigrator
{
    private readonly List<Hook> _hooks = [];

    // Where each registered table came from: the class, when there is one, and the model a copy was made of.
    private readonly Dictionary<DmTable, (Type? ModelType, DmTable Source)> _origins = new(ReferenceEqualityComparer.Instance);

    /// <summary>
    /// Adds code to run before the migrator changes any table, once for each table that it checks.
    /// </summary>
    /// <param name="hook">The code. It must use <see cref="DmMigrationHookContext.Transaction"/>.</param>
    /// <returns>This migrator.</returns>
    /// <remarks>
    /// <para>
    /// Use hooks to drop an object that stops the database from changing a table, such as a view, and to create it
    /// again with <see cref="AfterChanges(Func{DmMigrationHookContext, Task})"/>. Hooks run only for tables whose model
    /// changed, that were left pending, or that a forced run checks. Every hook added here runs before the first
    /// change, and every hook added with AfterChanges runs after the last one, in the order they were added.
    /// </para>
    /// <para>
    /// Hooks run inside the migrator's lock and transaction, so an exception from one undoes the whole run. MySQL and
    /// MariaDB have no such transaction: there, changes already made stay, and the next run calls the hooks again.
    /// Write hooks that can run more than once.
    /// </para>
    /// </remarks>
    public DmMigrator BeforeChanges(Func<DmMigrationHookContext, Task> hook) => AddHook(null, before: true, hook);

    /// <summary>
    /// Adds code to run before the migrator changes any table, when it checks the table of one model.
    /// </summary>
    /// <typeparam name="T">The model, which must be registered when the migrator runs.</typeparam>
    /// <param name="hook">The code. It must use <see cref="DmMigrationHookContext.Transaction"/>.</param>
    /// <returns>This migrator.</returns>
    /// <remarks>See <see cref="BeforeChanges(Func{DmMigrationHookContext, Task})"/>.</remarks>
    public DmMigrator BeforeChanges<T>(Func<DmMigrationHookContext, Task> hook) => BeforeChanges(typeof(T), hook);

    /// <summary>
    /// Adds code to run before the migrator changes any table, when it checks the table of one model.
    /// </summary>
    /// <param name="type">The model, which must be registered when the migrator runs.</param>
    /// <param name="hook">The code. It must use <see cref="DmMigrationHookContext.Transaction"/>.</param>
    /// <returns>This migrator.</returns>
    /// <remarks>See <see cref="BeforeChanges(Func{DmMigrationHookContext, Task})"/>.</remarks>
    public DmMigrator BeforeChanges(Type type, Func<DmMigrationHookContext, Task> hook)
    {
        ArgumentNullException.ThrowIfNull(type);
        return AddHook(type, before: true, hook);
    }

    /// <summary>
    /// Adds code to run after the migrator changed every table, once for each table that it checked.
    /// </summary>
    /// <param name="hook">The code. It must use <see cref="DmMigrationHookContext.Transaction"/>.</param>
    /// <returns>This migrator.</returns>
    /// <remarks>See <see cref="BeforeChanges(Func{DmMigrationHookContext, Task})"/>.</remarks>
    public DmMigrator AfterChanges(Func<DmMigrationHookContext, Task> hook) => AddHook(null, before: false, hook);

    /// <summary>
    /// Adds code to run after the migrator changed every table, when it checked the table of one model.
    /// </summary>
    /// <typeparam name="T">The model, which must be registered when the migrator runs.</typeparam>
    /// <param name="hook">The code. It must use <see cref="DmMigrationHookContext.Transaction"/>.</param>
    /// <returns>This migrator.</returns>
    /// <remarks>See <see cref="BeforeChanges(Func{DmMigrationHookContext, Task})"/>.</remarks>
    public DmMigrator AfterChanges<T>(Func<DmMigrationHookContext, Task> hook) => AfterChanges(typeof(T), hook);

    /// <summary>
    /// Adds code to run after the migrator changed every table, when it checked the table of one model.
    /// </summary>
    /// <param name="type">The model, which must be registered when the migrator runs.</param>
    /// <param name="hook">The code. It must use <see cref="DmMigrationHookContext.Transaction"/>.</param>
    /// <returns>This migrator.</returns>
    /// <remarks>See <see cref="BeforeChanges(Func{DmMigrationHookContext, Task})"/>.</remarks>
    public DmMigrator AfterChanges(Type type, Func<DmMigrationHookContext, Task> hook)
    {
        ArgumentNullException.ThrowIfNull(type);
        return AddHook(type, before: false, hook);
    }

    private DmMigrator AddHook(Type? modelType, bool before, Func<DmMigrationHookContext, Task> run)
    {
        ArgumentNullException.ThrowIfNull(run);
        _hooks.Add(new Hook(modelType, before, run));
        return this;
    }

    private bool AppliesTo(Hook hook, DmTable table) =>
        hook.ModelType is null
        || (
            _origins.TryGetValue(table, out var origin)
            && (origin.ModelType == hook.ModelType || ReferenceEquals(origin.Source, DmTableFactory.GetTable(hook.ModelType)))
        );

    // A hook for a model nobody registered would never run, and nothing would say so.
    private void RefuseHooksForUnregisteredModels()
    {
        if (_hooks.FirstOrDefault(h => !_tables.Any(t => AppliesTo(h, t)) && h.ModelType is not null) is { } hook)
        {
            throw new InvalidOperationException(
                $"A {(hook.Before ? nameof(BeforeChanges) : nameof(AfterChanges))} hook is for {hook.ModelType!.Name}, which is "
                    + "not registered with the migrator. Register it with AddTable."
            );
        }
    }

    private async Task RunHooksAsync(
        bool before,
        IDbConnection db,
        IDbTransaction? tx,
        IReadOnlyList<DmTableState> states,
        Dictionary<string, DmTableReconciliationResult>? reconciliations,
        CancellationToken cancellationToken
    )
    {
        foreach (var hook in _hooks.Where(h => h.Before == before))
        {
            foreach (var state in states.Where(s => AppliesTo(hook, s.Model)))
            {
                cancellationToken.ThrowIfCancellationRequested();
                await hook.Run(
                        new DmMigrationHookContext
                        {
                            Connection = db,
                            Transaction = tx,
                            ProviderType = db.GetDbProviderType(),
                            Table = state.Model,
                            ModelType = hook.ModelType ?? _origins[state.Model].ModelType,
                            Reconciliation = reconciliations?[state.TableKey],
                            CancellationToken = cancellationToken,
                        }
                    )
                    .ConfigureAwait(false);
            }
        }
    }

    private sealed class Hook(Type? modelType, bool before, Func<DmMigrationHookContext, Task> run)
    {
        public Type? ModelType { get; } = modelType;

        public bool Before { get; } = before;

        public Func<DmMigrationHookContext, Task> Run { get; } = run;
    }
}

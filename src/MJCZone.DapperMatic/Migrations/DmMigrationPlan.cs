namespace MJCZone.DapperMatic.Migrations;

/// <summary>
/// What a <see cref="DmMigrator"/> would do, worked out from the ledger and the models alone.
/// </summary>
public sealed class DmMigrationPlan
{
    /// <summary>
    /// Gets a value indicating whether the ledger table exists. Without it every table is
    /// <see cref="DmTableStatus.NotRecorded"/>.
    /// </summary>
    public bool LedgerExists { get; init; }

    /// <summary>
    /// Gets every registered table, in the order registered.
    /// </summary>
    public IReadOnlyList<DmTableState> Tables { get; init; } = [];

    /// <summary>
    /// Gets the tables that would be reconciled.
    /// </summary>
    public IReadOnlyList<DmTableState> ChangedTables => [.. Tables.Where(t => t.NeedsReconcile)];

    /// <summary>
    /// Gets the ledger keys of the tables declared with <see cref="DmMigrator.DropTable(string)"/> that no run has dropped
    /// yet. A run drops the ones that exist.
    /// </summary>
    public IReadOnlyList<string> TablesToDrop { get; init; } = [];

    /// <summary>
    /// Gets every registered sequence, function and view, in the order registered. Those for another kind of database are left out.
    /// </summary>
    public IReadOnlyList<DmObjectState> Objects { get; init; } = [];

    /// <summary>
    /// Gets the ledger keys of the sequences, functions and views declared as dropped that no run has dropped yet.
    /// </summary>
    public IReadOnlyList<string> ObjectsToDrop { get; init; } = [];

    /// <summary>
    /// Gets a value indicating whether running the migrator would do anything.
    /// </summary>
    public bool HasChanges =>
        !LedgerExists
        || Tables.Any(t => t.NeedsReconcile)
        || TablesToDrop.Count > 0
        || Objects.Any(o => o.NeedsApply)
        || ObjectsToDrop.Count > 0;
}

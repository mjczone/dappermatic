using MJCZone.DapperMatic.Models;

namespace MJCZone.DapperMatic.Migrations;

/// <summary>
/// What a migration run did with one table.
/// </summary>
public sealed class DmTableMigrationResult
{
    /// <summary>
    /// Gets the table's state as the run found it.
    /// </summary>
    public required DmTableState State { get; init; }

    /// <summary>
    /// Gets what the run did with the table.
    /// </summary>
    public required DmTableMigrationOutcome Outcome { get; init; }

    /// <summary>
    /// Gets what reconciling the table did, or null when it was not reconciled. An unchanged table has one
    /// when its policies were created again, because a column of another table that they use changed.
    /// </summary>
    public DmTableReconciliationResult? Reconciliation { get; init; }

    /// <summary>
    /// Returns the table key and outcome.
    /// </summary>
    /// <returns>The table key and outcome.</returns>
    public override string ToString() => $"{State.TableKey}: {Outcome}";
}

using System.Data;
using MJCZone.DapperMatic.Models;

namespace MJCZone.DapperMatic.Providers.Sqlite;

public partial class SqliteMethods
{
    /// <inheritdoc/>
    public override async Task<DmProviderElementPlan> GetProviderElementPlanAsync(
        IDbConnection db,
        DmTable table,
        string existingTableName,
        bool applyChanges,
        bool applyDrops,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        ArgumentNullException.ThrowIfNull(table);
        return (
            await PlanElementsAsync(db, table, existingTableName, applyChanges, applyDrops, tx, cancellationToken)
                .ConfigureAwait(false)
        ).Plan;
    }

    /// <inheritdoc/>
    public override Task ReadProviderElementsAsync(
        IDbConnection db,
        string? schemaName,
        IReadOnlyList<DmTable> tables,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    ) => ReadTriggersAsync(db, schemaName, tables, tx, cancellationToken);

    /// <inheritdoc/>
    public override async Task<DmProviderElementPlan> ApplyProviderElementsAsync(
        IDbConnection db,
        DmTable table,
        bool applyChanges,
        bool applySharedChanges,
        bool applyDrops,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        ArgumentNullException.ThrowIfNull(table);
        var (plan, statements) = await PlanElementsAsync(
                db,
                table,
                table.TableName,
                applyChanges,
                applyDrops,
                tx,
                cancellationToken
            )
            .ConfigureAwait(false);
        await ExecuteTogetherAsync(db, statements, tx, cancellationToken).ConfigureAwait(false);
        return plan;
    }

    /// <summary>
    /// Compares the SQLite elements of a model with the database.
    /// </summary>
    /// <returns>The plan, and the statements that carry it out.</returns>
    private async Task<(DmProviderElementPlan Plan, List<string> Statements)> PlanElementsAsync(
        IDbConnection db,
        DmTable table,
        string existingTableName,
        bool applyChanges,
        bool applyDrops,
        IDbTransaction? tx,
        CancellationToken cancellationToken
    )
    {
        var own = table.ProviderElements.Where(e => e.ProviderType == ProviderType).ToList();
        if (own.Find(e => e is not DmSqliteTrigger and not DmDroppedTrigger) is { } unknown)
        {
            throw new NotSupportedException($"Table '{table.TableName}' has {unknown}, which the SQLite provider does not know.");
        }

        var changes = new List<DmProviderElementChange>();
        var statements = new List<string>();
        var drift = new List<DmSchemaDrift>();
        await PlanTriggersAsync(
                db,
                table,
                existingTableName,
                applyChanges,
                applyDrops,
                changes,
                statements,
                drift,
                tx,
                cancellationToken
            )
            .ConfigureAwait(false);
        var plan = new DmProviderElementPlan
        {
            Changes = changes,
            Drift = drift,
            Ignored = [.. table.ProviderElements.Except(own)],
        };
        return (plan, statements);
    }
}

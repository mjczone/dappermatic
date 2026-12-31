using System.Data;
using MJCZone.DapperMatic.Models;
using MJCZone.DapperMatic.Providers.Base;

namespace MJCZone.DapperMatic.Providers.MySql;

public partial class MySqlMethods
{
    /// <inheritdoc/>
    public override bool HasTransactionalSchemaChanges => false;

    /// <inheritdoc/>
    /// <remarks>MySQL commits schema changes implicitly, and a failed statement leaves nothing behind.</remarks>
    protected override bool SurvivesRefusalWithoutSavepoint => true;

    /// <inheritdoc/>
    public override DatabaseMigrationScope CreateMigrationScope(IDbConnection db) => new MySqlMigrationScope(db);

    /// <inheritdoc/>
    public override async Task<DmChangeRefusals> GetChangeRefusalsAsync(
        IDbConnection db,
        DmTable table,
        DmChangeRelease? release = null,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        ArgumentNullException.ThrowIfNull(table);

        // MariaDB renames the column in the expression of a generated column too
        var refusals =
            table.Columns.Exists(c => c.GeneratedExpression is not null)
            && !(await GetServerAsync(db, tx, cancellationToken).ConfigureAwait(false)).IsMariaDb
                ? new MySqlChangeRefusals(table)
                : DmChangeRefusals.None;
        return await AddTriggerRefusalsAsync(refusals, db, table, release, tx, cancellationToken).ConfigureAwait(false);
    }

    /// <inheritdoc/>
    /// <remarks>Both databases change a column that a trigger uses. Dropping the trigger first could not be undone.</remarks>
    public override bool NeedsRelease(DmColumnAlteration alteration) => false;

    /// <inheritdoc/>
    public override bool CanRenameInPlace(DmSchemaElementType elementType) =>
        elementType is DmSchemaElementType.Index or DmSchemaElementType.UniqueConstraint;
}

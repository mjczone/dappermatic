using System.Data;
using MJCZone.DapperMatic.Models;
using MJCZone.DapperMatic.Providers.Base;

namespace MJCZone.DapperMatic.Providers.MySql;

public partial class MySqlMethods
{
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
        if (!table.Columns.Exists(c => c.GeneratedExpression is not null))
        {
            return DmChangeRefusals.None;
        }

        // MariaDB renames the column in the expression too
        var (isMariaDb, _, _) = await GetServerAsync(db, tx, cancellationToken).ConfigureAwait(false);
        return isMariaDb ? DmChangeRefusals.None : new MySqlChangeRefusals(table);
    }

    /// <inheritdoc/>
    public override bool CanRenameInPlace(DmSchemaElementType elementType) =>
        elementType is DmSchemaElementType.Index or DmSchemaElementType.UniqueConstraint;
}

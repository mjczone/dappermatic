using System.Data;
using MJCZone.DapperMatic.Models;
using MJCZone.DapperMatic.Providers.Base;

namespace MJCZone.DapperMatic.Providers.PostgreSql;

public partial class PostgreSqlMethods
{
    /// <inheritdoc/>
    /// <remarks>PostgreSQL aborts a transaction outright when a statement in it fails.</remarks>
    protected override (string Save, string Rollback, string? Release)? SavepointSql =>
        (
            "SAVEPOINT dm_reconcile_alter",
            "ROLLBACK TO SAVEPOINT dm_reconcile_alter",
            "RELEASE SAVEPOINT dm_reconcile_alter"
        );

    /// <inheritdoc/>
    public override DatabaseMigrationScope CreateMigrationScope(IDbConnection db) => new PostgreSqlMigrationScope(db);

    /// <inheritdoc/>
    public override bool CanRenameInPlace(DmSchemaElementType elementType) => true;
}

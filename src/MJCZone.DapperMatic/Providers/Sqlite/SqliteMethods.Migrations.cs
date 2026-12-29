using System.Data;
using System.Data.Common;
using MJCZone.DapperMatic.Models;
using MJCZone.DapperMatic.Providers.Base;

namespace MJCZone.DapperMatic.Providers.Sqlite;

public partial class SqliteMethods
{
    /// <inheritdoc/>
    protected override (string Save, string Rollback, string? Release)? SavepointSql =>
        ("SAVEPOINT dm_reconcile_alter", "ROLLBACK TO dm_reconcile_alter", "RELEASE dm_reconcile_alter");

    /// <inheritdoc/>
    public override DatabaseMigrationScope CreateMigrationScope(IDbConnection db) =>
        new SqliteMigrationScope(db, tableName => GetSchemaQualifiedIdentifierName(null, tableName));

    /// <inheritdoc/>
    public override bool CanRenameInPlace(DmSchemaElementType elementType) => elementType is DmSchemaElementType.Index;

    /// <inheritdoc/>
    /// <remarks>
    /// Rebuilding a table throws an <see cref="InvalidOperationException"/> around SQLite's own error when a trigger would
    /// stop working.
    /// </remarks>
    protected override bool IsRefusal(Exception exception) =>
        base.IsRefusal(exception) || exception is InvalidOperationException { InnerException: DbException };
}

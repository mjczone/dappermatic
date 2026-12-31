using System.Data;
using System.Data.Common;
using MJCZone.DapperMatic.Models;
using MJCZone.DapperMatic.Providers.Base;

namespace MJCZone.DapperMatic.Providers.Sqlite;

public partial class SqliteMethods
{
    /// <inheritdoc/>
    public override DatabaseMigrationScope CreateMigrationScope(IDbConnection db) =>
        new SqliteMigrationScope(db, tableName => GetSchemaQualifiedIdentifierName(null, tableName));

    /// <inheritdoc/>
    public override Task<DmChangeRefusals> GetChangeRefusalsAsync(
        IDbConnection db,
        DmTable table,
        DmChangeRelease? release = null,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    ) => AddTriggerRefusalsAsync(DmChangeRefusals.None, db, table, release, tx, cancellationToken);

    /// <inheritdoc/>
    /// <remarks>Rebuilding a table keeps its triggers.</remarks>
    public override bool NeedsRelease(DmColumnAlteration alteration) => false;

    /// <inheritdoc/>
    public override bool CanRenameInPlace(DmSchemaElementType elementType) => elementType is DmSchemaElementType.Index;

    /// <inheritdoc/>
    protected override (string Save, string Rollback, string? Release)? GetSavepointSql(string name) =>
        ($"SAVEPOINT {name}", $"ROLLBACK TO {name}", $"RELEASE {name}");

    /// <inheritdoc/>
    /// <remarks>
    /// Rebuilding a table throws an <see cref="InvalidOperationException"/> around SQLite's own error when a trigger would
    /// stop working.
    /// </remarks>
    protected override bool IsRefusal(Exception exception) =>
        base.IsRefusal(exception) || exception is InvalidOperationException { InnerException: DbException };
}

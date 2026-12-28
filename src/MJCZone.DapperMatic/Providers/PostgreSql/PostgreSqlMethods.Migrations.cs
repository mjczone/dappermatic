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

    /// <inheritdoc/>
    /// <remarks>
    /// <c>DropTableIfExistsAsync</c> drops with CASCADE, which also drops the views that use
    /// the table and the foreign keys that reference it.
    /// </remarks>
    public override async Task<bool> DropOnlyTableIfExistsAsync(
        IDbConnection db,
        string? schemaName,
        string tableName,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        if (!await DoesTableExistAsync(db, schemaName, tableName, tx, cancellationToken).ConfigureAwait(false))
        {
            return false;
        }

        (schemaName, tableName, _) = NormalizeNames(schemaName, tableName);
        await ExecuteAsync(
                db,
                $"DROP TABLE {GetSchemaQualifiedIdentifierName(schemaName, tableName)}",
                tx: tx,
                cancellationToken: cancellationToken
            )
            .ConfigureAwait(false);
        return true;
    }

    /// <inheritdoc/>
    /// <remarks>
    /// <c>DropIndexIfExistsAsync</c> drops with CASCADE, which also drops the foreign keys that need a unique index.
    /// </remarks>
    public override async Task<bool> DropOnlyIndexIfExistsAsync(
        IDbConnection db,
        string? schemaName,
        string tableName,
        string indexName,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        if (!await DoesIndexExistAsync(db, schemaName, tableName, indexName, tx, cancellationToken).ConfigureAwait(false))
        {
            return false;
        }

        (schemaName, _, indexName) = NormalizeNames(schemaName, tableName, indexName);
        await ExecuteAsync(
                db,
                $"DROP INDEX {GetSchemaQualifiedIdentifierName(schemaName, indexName)}",
                tx: tx,
                cancellationToken: cancellationToken
            )
            .ConfigureAwait(false);
        return true;
    }
}

using System.Data;
using MJCZone.DapperMatic.Models;
using MJCZone.DapperMatic.Providers.Base;

namespace MJCZone.DapperMatic.Providers.PostgreSql;

public partial class PostgreSqlMethods
{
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
        var functions = await GetOwnTriggerFunctionsAsync(db, schemaName, tableName, tx, cancellationToken)
            .ConfigureAwait(false);
        await ExecuteTogetherAsync(db, [SqlDropOnlyTable(schemaName, tableName), .. functions], tx, cancellationToken)
            .ConfigureAwait(false);
        return true;
    }

    /// <inheritdoc/>
    /// <remarks>PostgreSQL does not look into the function of a trigger when a column changes.</remarks>
    public override Task<DmChangeRefusals> GetChangeRefusalsAsync(
        IDbConnection db,
        DmTable table,
        DmChangeRelease? release = null,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    ) => AddTriggerRefusalsAsync(DmChangeRefusals.None, db, table, release, tx, cancellationToken);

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
                SqlDropOnlyIndex(schemaName, indexName),
                tx: tx,
                cancellationToken: cancellationToken
            )
            .ConfigureAwait(false);
        return true;
    }

    /// <inheritdoc/>
    public override async Task<List<DmTable>> GetReferencingTablesAsync(
        IDbConnection db,
        string? schemaName,
        string tableName,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        const string sql = """
            SELECT DISTINCT s.nspname AS schema_name, t.relname AS table_name
            FROM pg_catalog.pg_constraint fk
                INNER JOIN pg_catalog.pg_class t ON t.oid = fk.conrelid
                INNER JOIN pg_catalog.pg_namespace s ON s.oid = t.relnamespace
                INNER JOIN pg_catalog.pg_class rt ON rt.oid = fk.confrelid
                INNER JOIN pg_catalog.pg_namespace rs ON rs.oid = rt.relnamespace
            WHERE fk.contype = 'f' AND lower(rs.nspname) = lower(@schemaName) AND lower(rt.relname) = lower(@tableName)
            ORDER BY schema_name, table_name
            """;
        var names = await QueryAsync<(string schema_name, string table_name)>(
                db,
                sql,
                new { schemaName = NormalizeSchemaName(schemaName), tableName = NormalizeName(tableName) },
                tx: tx,
                cancellationToken: cancellationToken
            )
            .ConfigureAwait(false);
        return await GetTablesByNameAsync(db, names, tx, cancellationToken).ConfigureAwait(false);
    }

    /// <inheritdoc/>
    /// <remarks>PostgreSQL aborts a transaction outright when a statement in it fails.</remarks>
    protected override (string Save, string Rollback, string? Release)? GetSavepointSql(string name) =>
        ($"SAVEPOINT {name}", $"ROLLBACK TO SAVEPOINT {name}", $"RELEASE SAVEPOINT {name}");
}

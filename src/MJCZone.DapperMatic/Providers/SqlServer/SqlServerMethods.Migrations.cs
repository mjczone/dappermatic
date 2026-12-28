using System.Data;
using System.Data.Common;
using System.Globalization;
using Dapper;
using MJCZone.DapperMatic.Models;
using MJCZone.DapperMatic.Providers.Base;

namespace MJCZone.DapperMatic.Providers.SqlServer;

public partial class SqlServerMethods
{
    /// <inheritdoc/>
    protected override (string Save, string Rollback, string? Release)? SavepointSql =>
        ("SAVE TRANSACTION dm_reconcile_alter", "ROLLBACK TRANSACTION dm_reconcile_alter", null);

    /// <inheritdoc/>
    public override DatabaseMigrationScope CreateMigrationScope(IDbConnection db) => new SqlServerMigrationScope(db);

    /// <inheritdoc/>
    /// <remarks>
    /// Under READ COMMITTED a query waits behind another connection's uncommitted rows until the command times out, so the
    /// query runs with a lock timeout of zero.
    /// </remarks>
    public override async Task<TResult?> ReadWithoutWaitingAsync<TResult>(
        IDbConnection db,
        Func<Task<TResult?>> read,
        CancellationToken cancellationToken = default
    )
        where TResult : class
    {
        var previous = await db.ExecuteScalarAsync<int>(
                new CommandDefinition("SELECT @@LOCK_TIMEOUT", cancellationToken: cancellationToken)
            )
            .ConfigureAwait(false);
        await db.ExecuteAsync(new CommandDefinition("SET LOCK_TIMEOUT 0", cancellationToken: cancellationToken))
            .ConfigureAwait(false);

        try
        {
            return await read().ConfigureAwait(false);
        }
        catch (DbException exception) when (DmDatabaseErrors.Classify(exception) == DmDatabaseErrorKind.Timeout)
        {
            return null;
        }
        finally
        {
            await db.ExecuteAsync(
                    new CommandDefinition(
                        $"SET LOCK_TIMEOUT {previous.ToString(CultureInfo.InvariantCulture)}",
                        cancellationToken: CancellationToken.None
                    )
                )
                .ConfigureAwait(false);
        }
    }

    /// <inheritdoc/>
    public override bool CanRenameInPlace(DmSchemaElementType elementType) => true;

    /// <inheritdoc/>
    /// <remarks>A length beyond what the type can state is written as <c>max</c>.</remarks>
    public override string GetLengthArgument(string sqlType, int length)
    {
        var longest = sqlType.StartsWith("nvarchar", StringComparison.OrdinalIgnoreCase)
            ? SqlServerTypeMapping.MaxUnicodeLength
            : SqlServerTypeMapping.MaxNonUnicodeLength;
        return length > longest ? "max" : base.GetLengthArgument(sqlType, length);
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
            SELECT DISTINCT s.name AS schema_name, t.name AS table_name
            FROM sys.foreign_keys fk
                INNER JOIN sys.tables t ON t.object_id = fk.parent_object_id
                INNER JOIN sys.schemas s ON s.schema_id = t.schema_id
                INNER JOIN sys.tables rt ON rt.object_id = fk.referenced_object_id
                INNER JOIN sys.schemas rs ON rs.schema_id = rt.schema_id
            WHERE rs.name = @schemaName AND rt.name = @tableName
            ORDER BY s.name, t.name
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
    /// <remarks>
    /// SQL Server ends the whole transaction on some ALTER COLUMN refusals. A transaction it has ended can no longer even
    /// run a query, so a failure to ask counts as closed.
    /// </remarks>
    protected override async Task<bool> IsTransactionOpenAsync(
        IDbConnection db,
        IDbTransaction tx,
        CancellationToken cancellationToken
    )
    {
        try
        {
            return await db.ExecuteScalarAsync<int>(
                    new CommandDefinition("SELECT XACT_STATE()", transaction: tx, cancellationToken: cancellationToken)
                )
                .ConfigureAwait(false) == 1;
        }
        catch (Exception ex) when (ex is DbException or InvalidOperationException)
        {
            return false;
        }
    }
}

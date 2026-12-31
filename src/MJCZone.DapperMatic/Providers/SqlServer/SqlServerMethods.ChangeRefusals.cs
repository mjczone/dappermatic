using System.Data;
using MJCZone.DapperMatic.Models;

namespace MJCZone.DapperMatic.Providers.SqlServer;

public partial class SqlServerMethods
{
    /// <inheritdoc/>
    /// <remarks>
    /// SQL Server ends the whole transaction when it refuses one of these changes. Probed against SQL Server 2017 and
    /// 2022: views and functions created WITH SCHEMABINDING, security policies and computed columns refuse any
    /// alteration or rename of a column they use, and so do filtered indexes and statistics whose filter uses it. Check
    /// constraints do not refuse alterations, and renaming a column
    /// drops and re-creates them, so they are left out.
    /// </remarks>
    public override async Task<DmChangeRefusals> GetChangeRefusalsAsync(
        IDbConnection db,
        DmTable table,
        DmChangeRelease? release = null,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        const string statisticsSql = """
            SELECT DISTINCT COL_NAME(sc.object_id, sc.column_id)
            FROM sys.stats s
            JOIN sys.stats_columns sc ON sc.object_id = s.object_id AND sc.stats_id = s.stats_id
            WHERE s.object_id = OBJECT_ID(@table) AND s.user_created = 1
            """;

        var dependents = await GetDependentsAsync(db, table.SchemaName, table.TableName, tx, cancellationToken)
            .ConfigureAwait(false);
        var statistics = await QueryAsync<string>(
                db,
                statisticsSql,
                new { table = GetSchemaQualifiedIdentifierName(table.SchemaName, table.TableName) },
                tx: tx,
                cancellationToken: cancellationToken
            )
            .ConfigureAwait(false);
        var (sql, parameters) = SqlGetReferencedColumns(table.SchemaName, table.TableName);
        var referenced = await QueryAsync<string>(db, sql, parameters, tx: tx, cancellationToken: cancellationToken)
            .ConfigureAwait(false);
        if (dependents.Count == 0)
        {
            return await AddTriggerRefusalsAsync(
                    new SqlServerChangeRefusals(table, [], [], statistics, referenced),
                    db,
                    table,
                    release,
                    tx,
                    cancellationToken
                )
                .ConfigureAwait(false);
        }

        // The policies of the models step aside for a change, and those of the table go along with it when it is dropped
        var released = release is null
            ? []
            : (
                await GetReleasablePoliciesAsync(db, release, table.TableName, tx, cancellationToken).ConfigureAwait(false)
            )
                .SelectMany(p => GetObjectIds(p.Stored))
                .ToHashSet();
        var stored = await GetStoredPoliciesAsync(db, table.SchemaName, table.TableName, null, tx, cancellationToken)
            .ConfigureAwait(false);
        var dropped = stored.Where(p => !p.CoversOtherTables).SelectMany(GetObjectIds).ToHashSet();
        var refusals = new SqlServerChangeRefusals(
            table,
            [.. dependents.Where(d => !released.Contains(d.DependentId))],
            [.. dependents.Where(d => !dropped.Contains(d.DependentId))],
            statistics,
            referenced
        );
        return await AddTriggerRefusalsAsync(refusals, db, table, release, tx, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// Finds what is bound to a table: the column each object uses, or null for the table itself, what it is, 1 for a part of
    /// the table, such as a computed column or an index, and its object ID.
    /// </summary>
    private async Task<List<(string? ColumnName, string Dependent, int IsPartOfTable, int DependentId)>> GetDependentsAsync(
        IDbConnection db,
        string? schemaName,
        string tableName,
        IDbTransaction? tx,
        CancellationToken cancellationToken
    )
    {
        var (sql, parameters) = SqlGetDependents(schemaName, tableName);
        return await QueryAsync<(string? ColumnName, string Dependent, int IsPartOfTable, int DependentId)>(
                db,
                sql,
                parameters,
                tx: tx,
                cancellationToken: cancellationToken
            )
            .ConfigureAwait(false);
    }
}

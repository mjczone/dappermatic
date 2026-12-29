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
        // By default only db_owner may read sys.sql_expression_dependencies. Without the permission these refusals
        // are not found, and one fails the run with SQL Server's own error.
        const string dependentsSql = """
            IF HAS_PERMS_BY_NAME('sys.sql_expression_dependencies', 'OBJECT', 'SELECT') = 1
                SELECT DISTINCT
                    COL_NAME(d.referenced_id, d.referenced_minor_id) AS ColumnName,
                    CASE
                        WHEN d.referencing_class = 7 THEN 'filtered index ' + i.name
                        WHEN d.referencing_class = 9 THEN 'filtered statistics ' + s.name
                        WHEN o.type = 'V' THEN 'view ' + SCHEMA_NAME(o.schema_id) + '.' + o.name
                        WHEN o.type = 'SP' THEN 'security policy ' + SCHEMA_NAME(o.schema_id) + '.' + o.name
                        WHEN o.type = 'U' THEN 'computed column ' + COL_NAME(d.referencing_id, d.referencing_minor_id)
                        ELSE 'function ' + SCHEMA_NAME(o.schema_id) + '.' + o.name
                    END AS Dependent,
                    CASE WHEN d.referencing_id = d.referenced_id THEN 1 ELSE 0 END AS IsPartOfTable
                FROM sys.sql_expression_dependencies d
                JOIN sys.objects o ON o.object_id = d.referencing_id
                LEFT JOIN sys.indexes i
                    ON d.referencing_class = 7 AND i.object_id = d.referencing_id AND i.index_id = d.referencing_minor_id
                LEFT JOIN sys.stats s
                    ON d.referencing_class = 9 AND s.object_id = d.referencing_id AND s.stats_id = d.referencing_minor_id
                WHERE d.referenced_id = OBJECT_ID(@table)
                  AND d.is_schema_bound_reference = 1
                  AND o.type NOT IN ('C', 'D')
            """;
        const string statisticsSql = """
            SELECT DISTINCT COL_NAME(sc.object_id, sc.column_id)
            FROM sys.stats s
            JOIN sys.stats_columns sc ON sc.object_id = s.object_id AND sc.stats_id = s.stats_id
            WHERE s.object_id = OBJECT_ID(@table) AND s.user_created = 1
            """;

        var parameters = new { table = GetSchemaQualifiedIdentifierName(table.SchemaName, table.TableName) };
        var dependents = await QueryAsync<(string? ColumnName, string Dependent, int IsPartOfTable)>(
                db,
                dependentsSql,
                parameters,
                tx: tx,
                cancellationToken: cancellationToken
            )
            .ConfigureAwait(false);
        var statistics = await QueryAsync<string>(
                db,
                statisticsSql,
                parameters,
                tx: tx,
                cancellationToken: cancellationToken
            )
            .ConfigureAwait(false);

        return new SqlServerChangeRefusals(table, dependents, statistics);
    }
}

using System.Data;
using MJCZone.DapperMatic.Models;

namespace MJCZone.DapperMatic.Providers.PostgreSql;

public partial class PostgreSqlMethods
{
    /// <inheritdoc/>
    protected override Task<bool?> HasSameStoredExpressionsAsync(
        IDbConnection db,
        DmIndex declared,
        DmIndex stored,
        IDbTransaction? tx,
        CancellationToken cancellationToken
    )
    {
        // PostgreSQL rewrites the declared index too, on an empty temporary table. It has the name of the real one, which an
        // expression can use.
        async Task<bool?> CompareAsync(IDbTransaction? transaction)
        {
            Task<string?> TryAsync(string sql) =>
                TryChangeAsync(
                    db,
                    () => ExecuteAsync(db, sql, tx: transaction, cancellationToken: cancellationToken),
                    transaction,
                    cancellationToken
                );

            var refusal = await TryAsync(
                    SqlCreateComparisonTable(stored.SchemaName, stored.TableName, stored.TableName)
                )
                .ConfigureAwait(false);
            if (refusal is not null)
            {
                return null;
            }

            var index = declared.With(declared.Columns, [], declared.Condition);
            index.SchemaName = TemporarySchema;
            index.TableName = stored.TableName;
            var rewritten = await TryAsync(SqlCreateIndex(index)).ConfigureAwait(false) is null
                ? await ReadIndexesAsync(
                        db,
                        SqlGetIndexes("schemas.oid = pg_catalog.pg_my_temp_schema() AND tables.relname = @TableName"),
                        new { stored.TableName },
                        transaction,
                        cancellationToken
                    )
                    .ConfigureAwait(false)
                : [];
            await TryAsync(SqlDropTable(TemporarySchema, stored.TableName)).ConfigureAwait(false);

            return rewritten.Count == 1 && HaveSameExpressions(rewritten[0], stored);
        }

        return InTransactionAsync(db, tx, CompareAsync, commit: false, cancellationToken);
    }

    private async Task<List<DmIndex>> ReadIndexesAsync(
        IDbConnection db,
        string sql,
        object parameters,
        IDbTransaction? tx,
        CancellationToken cancellationToken
    )
    {
        var results = await QueryAsync<(
            string schema_name,
            string table_name,
            string index_name,
            bool is_unique,
            bool is_key,
            string? column_name,
            string? expression,
            bool is_descending,
            string? condition,
            string? other_features
        )>(db, sql, parameters, tx: tx, cancellationToken: cancellationToken)
            .ConfigureAwait(false);

        return
        [
            .. results
                .GroupBy(r => (r.schema_name, r.table_name, r.index_name))
                .Select(g => new DmIndex(
                    g.Key.schema_name,
                    g.Key.table_name,
                    g.Key.index_name,
                    [
                        .. g.Where(r => r.is_key)
                            .Select(r =>
                            {
                                var order = r.is_descending ? DmColumnOrder.Descending : DmColumnOrder.Ascending;
                                return r.column_name is null
                                    ? DmOrderedColumn.FromExpression(r.expression!, order)
                                    : new DmOrderedColumn(r.column_name, order);
                            }),
                    ],
                    g.First().is_unique
                )
                {
                    IncludedColumns = [.. g.Where(r => !r.is_key).Select(r => r.column_name!)],
                    Condition = g.First().condition is { } condition
                        ? SqlExpressionText.StripParentheses(condition)
                        : null,
                    OtherFeatures = g.First().other_features,
                }),
        ];
    }
}

using System.Data;
using MJCZone.DapperMatic.Models;

namespace MJCZone.DapperMatic.Providers.PostgreSql;

public partial class PostgreSqlMethods
{
    /// <inheritdoc/>
    public override async Task<DmColumn> GetSupportedColumnAsync(
        IDbConnection db,
        DmColumn column,
        DmColumn? existing = null,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        column = await base.GetSupportedColumnAsync(db, column, existing, tx, cancellationToken).ConfigureAwait(false);
        column = await WithTypeOfSchemaAsync(db, column, tx, cancellationToken).ConfigureAwait(false);
        if (
            column.GetGeneratedExpression(ProviderType) is null
            || column.IsStored
            || await GetDatabaseVersionAsync(db, tx, cancellationToken).ConfigureAwait(false) >= new Version(18, 0)
        )
        {
            return column;
        }

        var supported = column.Copy();
        supported.IsStored = true;
        return supported;
    }

    /// <inheritdoc/>
    protected override Task<bool?> HasSameGeneratedExpressionAsync(
        IDbConnection db,
        string expression,
        DmColumn stored,
        IDbTransaction? tx,
        CancellationToken cancellationToken
    )
    {
        // PostgreSQL rewrites the declared expression too, on an empty temporary table with the name of the real one
        async Task<bool?> CompareAsync(IDbTransaction? transaction)
        {
            Task<string?> TryAsync(string sql) =>
                TryChangeAsync(
                    db,
                    () => ExecuteAsync(db, sql, tx: transaction, cancellationToken: cancellationToken),
                    transaction,
                    cancellationToken
                );

            var refusal = await TryAsync(SqlCreateComparisonTable(stored.SchemaName, stored.TableName, stored.TableName))
                .ConfigureAwait(false);
            if (refusal is not null)
            {
                return null;
            }

            string? rewritten = null;
            var addColumn = SqlAddGeneratedColumnForComparison(
                TemporarySchema,
                stored.TableName,
                stored.ColumnName,
                stored.GetProviderDataType(ProviderType)!,
                expression
            );
            if (await TryAsync(addColumn).ConfigureAwait(false) is null)
            {
                var (sql, parameters) = SqlGetGeneratedExpression(TemporarySchema, stored.TableName, stored.ColumnName);
                rewritten = await ExecuteScalarAsync<string>(
                        db,
                        sql,
                        parameters,
                        tx: transaction,
                        cancellationToken: cancellationToken
                    )
                    .ConfigureAwait(false);
            }

            await TryAsync(SqlDropTable(TemporarySchema, stored.TableName)).ConfigureAwait(false);
            return rewritten is not null && SqlExpressionText.StripParentheses(rewritten) == stored.GeneratedExpression;
        }

        return InTransactionAsync(db, tx, CompareAsync, commit: false, cancellationToken);
    }

    /// <inheritdoc/>
    protected override async Task<List<string>> GetOtherColumnFeaturesAsync(
        IDbConnection db,
        DmColumn column,
        bool isDropped,
        IDbTransaction? tx,
        CancellationToken cancellationToken
    )
    {
        var (sql, parameters) = SqlGetOtherColumnFeatures(column.SchemaName, column.TableName, column.ColumnName);
        return await QueryAsync<string>(db, sql, parameters, tx: tx, cancellationToken: cancellationToken)
            .ConfigureAwait(false);
    }

    /// <inheritdoc/>
    /// <remarks>
    /// PostgreSQL 17 changes the expression itself, but not whether the column is stored, and not the expression of one that
    /// is not stored while the table has check constraints.
    /// </remarks>
    protected override async Task ReplaceGeneratedColumnAsync(
        IDbConnection db,
        DmTable table,
        DmColumn existing,
        DmColumn column,
        IDbTransaction? tx,
        CancellationToken cancellationToken
    )
    {
        var version = await GetDatabaseVersionAsync(db, tx, cancellationToken).ConfigureAwait(false);
        if (
            version < new Version(17, 0)
            || existing.IsStored != column.IsStored
            || (!existing.IsStored && table.CheckConstraints.Count > 0)
        )
        {
            await base.ReplaceGeneratedColumnAsync(db, table, existing, column, tx, cancellationToken)
                .ConfigureAwait(false);
            return;
        }

        await ExecuteAsync(
                db,
                SqlSetGeneratedExpression(
                    table.SchemaName,
                    table.TableName,
                    existing.ColumnName,
                    column.GetGeneratedExpression(ProviderType)!
                ),
                tx: tx,
                cancellationToken: cancellationToken
            )
            .ConfigureAwait(false);
    }
}

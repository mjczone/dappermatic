using System.Data;
using System.Data.Common;
using MJCZone.DapperMatic.Models;

namespace MJCZone.DapperMatic.Providers.SqlServer;

public partial class SqlServerMethods
{
    /// <inheritdoc/>
    public override Task<bool> SupportsIndexExpressionsAsync(
        IDbConnection db,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    ) => Task.FromResult(false);

    /// <inheritdoc/>
    /// <remarks>
    /// One statement drops the old index and creates the new one, so the old one stays if SQL Server refuses, also in a
    /// transaction that DapperMatic does not know of. SQL Server ends the caller's transaction when it finds two equal rows
    /// for a unique index, so they are looked for first.
    /// </remarks>
    protected override async Task ReplaceIndexAsync(
        IDbConnection db,
        DmIndex index,
        IDbTransaction? tx,
        CancellationToken cancellationToken
    )
    {
        if (
            index.IsUnique
            && await ExecuteScalarAsync<int>(db, SqlHasDuplicates(index), tx: tx, cancellationToken: cancellationToken)
                .ConfigureAwait(false) == 1
        )
        {
            throw new DuplicateRowsException(
                $"The unique index '{index.IndexName}' cannot be created, because some rows have the same values in its columns."
            );
        }

        await ExecuteAsync(db, SqlReplaceIndex(index), tx: tx, cancellationToken: cancellationToken)
            .ConfigureAwait(false);
    }

    /// <inheritdoc/>
    protected override void ValidateIndexExpression(string expression) => ValidateCondition(expression);

    /// <inheritdoc/>
    protected override async Task<bool?> HasSameStoredExpressionsAsync(
        IDbConnection db,
        DmIndex declared,
        DmIndex stored,
        IDbTransaction? tx,
        CancellationToken cancellationToken
    )
    {
        var table = await GetTableAsync(db, stored.SchemaName, stored.TableName, tx, cancellationToken)
            .ConfigureAwait(false);
        var columns = (table?.Columns ?? []).Select(c => c.ColumnName).Where(c => declared.UsesInCondition(c)).ToList();

        // SQL Server rewrites the declared condition too, on an empty temporary table. It refuses when a column in it is
        // not there yet.
        string? rewritten = null;
        await TryChangeAsync(
                db,
                async () =>
                    rewritten = await ExecuteScalarAsync<string>(
                            db,
                            SqlRewriteIndexCondition(stored.SchemaName, stored.TableName, columns, declared.Condition!),
                            tx: tx,
                            cancellationToken: cancellationToken
                        )
                        .ConfigureAwait(false),
                tx,
                cancellationToken
            )
            .ConfigureAwait(false);
        return rewritten is not null && SqlExpressionText.StripParentheses(rewritten) == stored.Condition;
    }

    /// <summary>
    /// The refusal of a unique index, found before SQL Server refuses it.
    /// </summary>
    private sealed class DuplicateRowsException : DbException
    {
        public DuplicateRowsException(string message)
            : base(message) { }
    }
}

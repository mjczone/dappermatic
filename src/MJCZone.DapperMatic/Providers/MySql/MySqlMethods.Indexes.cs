using System.Data;
using System.Text.RegularExpressions;
using MJCZone.DapperMatic.Models;

namespace MJCZone.DapperMatic.Providers.MySql;

public partial class MySqlMethods
{
    private const string IndexComparisonTable = "dm_index_comparison";

    /// <inheritdoc/>
    /// <remarks>
    /// MySQL and MariaDB cannot undo a drop, so one statement drops the old index and creates the new one. They also refuse to
    /// drop an index that a foreign key needs, unless the same statement creates one that can take its place.
    /// </remarks>
    protected override Task ReplaceIndexAsync(
        IDbConnection db,
        DmIndex index,
        IDbTransaction? tx,
        CancellationToken cancellationToken
    ) => ExecuteAsync(db, SqlReplaceIndex(index), tx: tx, cancellationToken: cancellationToken);

    /// <inheritdoc/>
    protected override void ValidateIndexExpression(string expression) => ValidateFilterCondition(expression);

    /// <inheritdoc/>
    protected override async Task<bool?> HasSameStoredExpressionsAsync(
        IDbConnection db,
        DmIndex declared,
        DmIndex stored,
        IDbTransaction? tx,
        CancellationToken cancellationToken
    )
    {
        // MySQL rewrites the declared index too, on an empty temporary table. The index is part of the statement that creates
        // the table, because CREATE INDEX commits the caller's transaction, even on a temporary table.
        List<string?> rewritten = [];
        var refusal = await TryChangeAsync(
                db,
                async () =>
                {
                    await ExecuteAsync(db, SqlDropIndexComparisonTable(), tx: tx, cancellationToken: cancellationToken)
                        .ConfigureAwait(false);
                    await ExecuteAsync(
                            db,
                            SqlCreateIndexComparisonTable(declared, stored.SchemaName, stored.TableName),
                            tx: tx,
                            cancellationToken: cancellationToken
                        )
                        .ConfigureAwait(false);
                    var keys = await QueryAsync<IndexKey>(
                            db,
                            SqlGetIndexComparison(),
                            tx: tx,
                            cancellationToken: cancellationToken
                        )
                        .ConfigureAwait(false);
                    rewritten =
                    [
                        .. keys.Select(k =>
                            k.Expression is null
                                ? null
                                : DmOrderedColumn.FromExpression(ReadExpression(k.Expression)).Expression
                        ),
                    ];
                    await ExecuteAsync(db, SqlDropIndexComparisonTable(), tx: tx, cancellationToken: cancellationToken)
                        .ConfigureAwait(false);
                },
                tx,
                cancellationToken
            )
            .ConfigureAwait(false);

        // Without its permission for temporary tables, MySQL refuses the one without the index too
        if (
            refusal is not null
            && await TryChangeAsync(
                    db,
                    async () =>
                    {
                        await ExecuteAsync(
                                db,
                                SqlCreateIndexComparisonTable(null, stored.SchemaName, stored.TableName),
                                tx: tx,
                                cancellationToken: cancellationToken
                            )
                            .ConfigureAwait(false);
                        await ExecuteAsync(
                                db,
                                SqlDropIndexComparisonTable(),
                                tx: tx,
                                cancellationToken: cancellationToken
                            )
                            .ConfigureAwait(false);
                    },
                    tx,
                    cancellationToken
                )
                .ConfigureAwait(false)
                is not null
        )
        {
            return null;
        }

        return rewritten.SequenceEqual(stored.Columns.Select(c => c.Expression));
    }

    // INFORMATION_SCHEMA and SHOW INDEX write \' for a quote
    private static string ReadExpression(string expression) => EscapedCharacter().Replace(expression, "$1");

    [GeneratedRegex(@"\\([\\'""])")]
    private static partial Regex EscapedCharacter();

    private sealed class IndexKey
    {
        public string? Expression { get; set; }
    }
}

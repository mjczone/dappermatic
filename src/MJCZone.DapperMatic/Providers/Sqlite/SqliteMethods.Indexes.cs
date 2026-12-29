using System.Data;
using MJCZone.DapperMatic.Models;

namespace MJCZone.DapperMatic.Providers.Sqlite;

public partial class SqliteMethods
{
    /// <inheritdoc/>
    public override Task<bool> SupportsIncludedColumnsAsync(
        IDbConnection db,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    ) => Task.FromResult(false);

    /// <inheritdoc/>
    public override Task<(DmIndex? Index, string? Note)> GetSupportedIndexAsync(
        IDbConnection db,
        DmIndex index,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        if (index is DmSqliteIndex own)
        {
            if (own.Collations.Count > own.Columns.Count)
            {
                throw new ArgumentException($"The index '{own.IndexName}' has more collations than keys.", nameof(index));
            }

            // The collation of an expression is a part of it
            var collations = own.Collations.ToList();
            var keys = own
                .Columns.Select(
                    (key, i) =>
                    {
                        if (key.Expression is null || string.IsNullOrWhiteSpace(collations.ElementAtOrDefault(i)))
                        {
                            return key;
                        }

                        var expression = $"{key.Expression} COLLATE {QuoteStoredName(collations[i]!.Trim())}";
                        collations[i] = null;
                        return DmOrderedColumn.FromExpression(expression, key.Order);
                    }
                )
                .ToList();
            own = (DmSqliteIndex)own.With(keys, own.IncludedColumns, own.Condition);
            own.Collations = collations;
            index = own;
        }

        return base.GetSupportedIndexAsync(db, index, tx, cancellationToken);
    }

    /// <inheritdoc/>
    /// <remarks>SQLite stores the expressions as they were written.</remarks>
    protected override Task<bool?> HasSameStoredExpressionsAsync(
        IDbConnection db,
        DmIndex declared,
        DmIndex stored,
        IDbTransaction? tx,
        CancellationToken cancellationToken
    ) =>
        Task.FromResult<bool?>(
            HaveSameFeatures(declared, stored)
                && SqliteIndexDefinition.IsSameExpression(declared.Condition, stored.Condition)
                && declared
                    .Columns.Zip(stored.Columns)
                    .All(c => SqliteIndexDefinition.IsSameExpression(c.First.Expression, c.Second.Expression))
        );
}

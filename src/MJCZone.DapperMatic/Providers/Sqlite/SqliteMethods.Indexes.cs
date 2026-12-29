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
    /// <remarks>SQLite stores the expressions as they were written.</remarks>
    protected override Task<bool?> HasSameStoredExpressionsAsync(
        IDbConnection db,
        DmIndex declared,
        DmIndex stored,
        IDbTransaction? tx,
        CancellationToken cancellationToken
    ) =>
        Task.FromResult<bool?>(
            SqliteIndexDefinition.IsSameExpression(declared.Condition, stored.Condition)
                && declared
                    .Columns.Zip(stored.Columns)
                    .All(c => SqliteIndexDefinition.IsSameExpression(c.First.Expression, c.Second.Expression))
        );
}

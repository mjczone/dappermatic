using System.Data;
using MJCZone.DapperMatic.Models;

namespace MJCZone.DapperMatic.Providers.Sqlite;

public partial class SqliteMethods
{
    /// <inheritdoc/>
    protected override Task<bool?> HasSameGeneratedExpressionAsync(
        IDbConnection db,
        string expression,
        DmColumn stored,
        IDbTransaction? tx,
        CancellationToken cancellationToken
    ) => Task.FromResult<bool?>(SqliteIndexDefinition.IsSameExpression(expression, stored.GeneratedExpression));

    /// <inheritdoc/>
    /// <remarks>SQLite rebuilds the table, so the column keeps its place, and nothing that uses it is dropped.</remarks>
    protected override Task ReplaceGeneratedColumnAsync(
        IDbConnection db,
        DmTable table,
        DmColumn existing,
        DmColumn column,
        IDbTransaction? tx,
        CancellationToken cancellationToken
    )
    {
        RequireNoForeignKey(table, existing.ColumnName);
        return AlterTableUsingRecreateTableStrategyAsync(
            db,
            table.SchemaName,
            table.TableName,
            _ => true,
            (_, definition) => definition.ReplaceGeneratedClause(existing.ColumnName, SqlGeneratedClause(column)),
            tx: tx,
            cancellationToken: cancellationToken
        );
    }
}

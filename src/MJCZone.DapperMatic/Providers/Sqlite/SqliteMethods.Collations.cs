using System.Data;
using MJCZone.DapperMatic.Models;

namespace MJCZone.DapperMatic.Providers.Sqlite;

public partial class SqliteMethods
{
    /// <inheritdoc/>
    /// <remarks>SQLite rebuilds the table, and compares the rows again for the unique constraints and indexes.</remarks>
    protected override Task ReplaceCollationAsync(
        IDbConnection db,
        DmTable table,
        DmColumn existing,
        string collation,
        IDbTransaction? tx,
        CancellationToken cancellationToken
    ) =>
        AlterTableUsingRecreateTableStrategyAsync(
            db,
            table.SchemaName,
            table.TableName,
            _ => true,
            (_, definition) => definition.ReplaceCollation(existing.ColumnName, SqlCollate(collation)),
            tx: tx,
            cancellationToken: cancellationToken
        );
}

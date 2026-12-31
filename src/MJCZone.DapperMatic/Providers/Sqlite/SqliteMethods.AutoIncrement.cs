using System.Data;
using MJCZone.DapperMatic.Models;

namespace MJCZone.DapperMatic.Providers.Sqlite;

public partial class SqliteMethods
{
    /// <inheritdoc/>
    /// <remarks>SQLite keeps only the last number, which is not the start once the table has rows.</remarks>
    public override bool HasSameAutoIncrement(DmColumn declared, DmColumn stored)
    {
        ArgumentNullException.ThrowIfNull(declared);
        ArgumentNullException.ThrowIfNull(stored);
        return declared.IsAutoIncrement == stored.IsAutoIncrement;
    }

    /// <inheritdoc/>
    protected internal override (long? Start, long? Step) GetSupportedAutoIncrement(long? start, long? step) =>
        (start > 1 ? start : null, null);

    /// <inheritdoc/>
    protected internal override string? DescribeAutoIncrementRefusal(DmTable table, DmColumn column)
    {
        ArgumentNullException.ThrowIfNull(table);
        ArgumentNullException.ThrowIfNull(column);
        var keys =
            table.PrimaryKeyConstraint?.Columns.Select(c => c.ColumnName).ToList()
            ?? [.. table.Columns.Where(c => c.IsPrimaryKey).Select(c => c.ColumnName)];
        return keys.Count == 1 && keys[0].Equals(column.ColumnName, StringComparison.OrdinalIgnoreCase)
            ? null
            : "SQLite allows it only for a column that is the primary key";
    }

    /// <inheritdoc/>
    /// <remarks>SQLite counts on from the last number that it gave.</remarks>
    protected override async Task CompleteAutoIncrementAsync(
        IDbConnection db,
        string? schemaName,
        string tableName,
        DmColumn column,
        IDbTransaction? tx,
        CancellationToken cancellationToken
    )
    {
        ArgumentNullException.ThrowIfNull(column);
        if (column.AutoIncrementStart is { } start)
        {
            var (sql, parameters) = SqlSetLastAutoIncrement(tableName, start - 1);
            await ExecuteAsync(db, sql, parameters, tx: tx, cancellationToken: cancellationToken).ConfigureAwait(false);
        }
    }

    /// <inheritdoc/>
    /// <remarks>Only AUTOINCREMENT counts. SQLite accepts any type name, and does not number a column of type serial.</remarks>
    protected override bool DetermineIsAutoIncrement(
        DmColumn column,
        object? providerSpecificMetadata = null,
        string? sqlTypeName = null
    )
    {
        ArgumentNullException.ThrowIfNull(column);
        return column.IsAutoIncrement;
    }

    /// <summary>
    /// Checks SQLite-specific metadata for auto-increment indicators.
    /// </summary>
    /// <param name="metadata">Provider-specific metadata object.</param>
    /// <returns>True if the metadata indicates auto-increment, false otherwise.</returns>
    protected override bool CheckProviderSpecificAutoIncrement(object metadata)
    {
        // SQLite's parser already sets IsAutoIncrement on the column during parsing
        // This is mainly here for consistency
        return metadata switch
        {
            bool isAutoIncrement => isAutoIncrement,
            int isAutoIncrement => isAutoIncrement == 1,
            _ => false,
        };
    }
}

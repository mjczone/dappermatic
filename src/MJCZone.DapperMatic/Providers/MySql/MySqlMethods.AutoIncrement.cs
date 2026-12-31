using System.Data;
using System.Globalization;
using System.Text.RegularExpressions;
using MJCZone.DapperMatic.Models;

namespace MJCZone.DapperMatic.Providers.MySql;

public partial class MySqlMethods
{
    /// <inheritdoc/>
    /// <remarks>MySQL keeps only the next number, which is not the start once the table has rows.</remarks>
    public override bool HasSameAutoIncrement(DmColumn declared, DmColumn stored)
    {
        ArgumentNullException.ThrowIfNull(declared);
        ArgumentNullException.ThrowIfNull(stored);
        return declared.IsAutoIncrement == stored.IsAutoIncrement;
    }

    /// <inheritdoc/>
    /// <remarks>MySQL wants the key of an auto-incremented column in the statement that adds the column.</remarks>
    public override Task<bool> CreateColumnOfModelAsync(
        IDbConnection db,
        DmColumn column,
        DmTable model,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        ArgumentNullException.ThrowIfNull(column);
        ArgumentNullException.ThrowIfNull(model);
        var keys = column.IsAutoIncrement
            ? new DmTable(
                model.SchemaName,
                model.TableName,
                primaryKey: model.PrimaryKeyConstraint is { } key && StartsWith(key.Columns, column) ? key : null,
                uniqueConstraints: [.. model.UniqueConstraints.Where(c => StartsWith(c.Columns, column))],
                indexes: [.. model.Indexes.Where(i => StartsWith(i.Columns, column))]
            )
            : null;
        return CreateColumnWithKeysAsync(db, column, keys, tx, cancellationToken);
    }

    /// <inheritdoc/>
    /// <remarks>The step is a setting of the server.</remarks>
    protected internal override (long? Start, long? Step) GetSupportedAutoIncrement(long? start, long? step) =>
        (start > 1 ? start : null, null);

    /// <inheritdoc/>
    protected internal override string? DescribeAutoIncrementRefusal(DmTable table, DmColumn column)
    {
        ArgumentNullException.ThrowIfNull(table);
        ArgumentNullException.ThrowIfNull(column);
        if (HasOtherAutoIncrement(table, column))
        {
            return "MySQL allows only one in a table";
        }

        var isFirstOfKey = table.PrimaryKeyConstraint is { } key
            ? StartsWith(key.Columns, column)
            : table.Columns.Find(c => c.IsPrimaryKey) is { } first && IsSameColumn(first.ColumnName, column);
        return
            isFirstOfKey
            || column.IsUnique
            || column.IsIndexed
            || table.UniqueConstraints.Exists(c => StartsWith(c.Columns, column))
            || table.Indexes.Exists(i => StartsWith(i.Columns, column))
            ? null
            : "MySQL allows it only for the first column of a key or an index";
    }

    /// <inheritdoc/>
    /// <remarks>
    /// MySQL accepts AUTO_INCREMENT only when a key starts with the column, so a column that is not the primary key becomes
    /// auto-incremented once its key exists.
    /// </remarks>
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
        var columnName = NormalizeName(column.ColumnName);
        var definition = await GetCompleteColumnDefinitionAsync(db, tableName, columnName, tx, cancellationToken)
            .ConfigureAwait(false);
        if (!MaskQuotedAndParenthesised(definition).Contains("AUTO_INCREMENT", StringComparison.OrdinalIgnoreCase))
        {
            await ExecuteAsync(
                    db,
                    SqlModifyColumn(schemaName, tableName, columnName, $"{definition} AUTO_INCREMENT"),
                    tx: tx,
                    cancellationToken: cancellationToken
                )
                .ConfigureAwait(false);
        }

        if (column.AutoIncrementStart is { } start)
        {
            await ExecuteAsync(
                    db,
                    SqlSetNextAutoIncrement(schemaName, tableName, start),
                    tx: tx,
                    cancellationToken: cancellationToken
                )
                .ConfigureAwait(false);
        }
    }

    /// <summary>
    /// Checks MySQL-specific metadata for auto-increment indicators.
    /// </summary>
    /// <param name="metadata">Provider-specific metadata object.</param>
    /// <returns>True if the metadata indicates auto-increment, false otherwise.</returns>
    protected override bool CheckProviderSpecificAutoIncrement(object metadata)
    {
        // MySQL uses EXTRA column that contains "auto_increment"
        return metadata switch
        {
            string extra => !string.IsNullOrWhiteSpace(extra)
                && extra.Contains("auto_increment", StringComparison.OrdinalIgnoreCase),
            _ => false,
        };
    }

    private static bool IsSameColumn(string columnName, DmColumn column) =>
        columnName.Equals(column.ColumnName, StringComparison.OrdinalIgnoreCase);

    private static bool StartsWith(IReadOnlyList<DmOrderedColumn> keys, DmColumn column) =>
        keys.Count > 0 && IsSameColumn(keys[0].ColumnName, column);

    /// <summary>
    /// Reads the next number of the auto-incremented column of a table.
    /// </summary>
    /// <remarks>MySQL 8 keeps an old one in INFORMATION_SCHEMA for a day, so it comes from SHOW CREATE TABLE.</remarks>
    private async Task<long?> GetNextAutoIncrementAsync(
        IDbConnection db,
        string tableName,
        IDbTransaction? tx,
        CancellationToken cancellationToken
    )
    {
        var results = await QueryAsync<(string Table, string CreateTable)>(
                db,
                SqlShowCreateTable(tableName),
                tx: tx,
                cancellationToken: cancellationToken
            )
            .ConfigureAwait(false);
        var options = results.FirstOrDefault().CreateTable?.Split('\n').LastOrDefault(l => l.StartsWith(')'));
        var next = NextAutoIncrement().Match(options ?? string.Empty);
        return long.TryParse(next.Groups[1].ValueSpan, CultureInfo.InvariantCulture, out var number) ? number : null;
    }

    // Before the comment of the table, which can have any text
    [GeneratedRegex(@"\A\)[^']*?\sAUTO_INCREMENT=(\d+)")]
    private static partial Regex NextAutoIncrement();
}

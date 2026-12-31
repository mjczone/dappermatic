using System.Data;
using MJCZone.DapperMatic.Models;

namespace MJCZone.DapperMatic.Providers.Sqlite;

public partial class SqliteMethods
{
    /// <summary>
    /// Creates a column if it does not already exist in the specified table.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="column">The column to create.</param>
    /// <param name="tx">The transaction to use, or null.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>A task that represents the asynchronous operation. The task result contains a boolean indicating whether the column was created.</returns>
    /// <exception cref="ArgumentException">Thrown when the table name or column name is null or whitespace.</exception>
    public override async Task<bool> CreateColumnIfNotExistsAsync(
        IDbConnection db,
        DmColumn column,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        if (string.IsNullOrWhiteSpace(column.TableName))
        {
            throw new ArgumentException("Table name is required", nameof(column));
        }

        if (string.IsNullOrWhiteSpace(column.ColumnName))
        {
            throw new ArgumentException("Column name is required", nameof(column));
        }

        // The names are set on the column below, and it can be part of a model that DmTableFactory shares
        column = column.Copy();
        RequireSupportedNames(new DmTable(column.SchemaName, column.TableName, [column]));

        var (_, tableName, columnName) = NormalizeNames(column.SchemaName, column.TableName, column.ColumnName);

        column = await GetSupportedColumnAsync(db, column, tx: tx, cancellationToken: cancellationToken)
            .ConfigureAwait(false);
        var dbVersion = await GetDatabaseVersionAsync(db, tx, cancellationToken).ConfigureAwait(false);
        var newIndexes = new List<DmIndex>();

        return await AlterTableUsingRecreateTableStrategyAsync(
                db,
                DefaultSchema,
                tableName,
                table =>
                {
                    return table.Columns.All(x => !x.ColumnName.Equals(columnName, StringComparison.OrdinalIgnoreCase));
                },
                (table, definition) =>
                {
                    RequireSupportedAutoIncrement(
                        new DmTable(null, tableName, [.. table.Columns, column], table.PrimaryKeyConstraint),
                        column
                    );
                    var constraints = new DmTable(null, tableName)
                    {
                        PrimaryKeyConstraint = table.PrimaryKeyConstraint,
                    };
                    definition.AddColumn(SqlInlineColumnDefinition(table, column, constraints, dbVersion));
                    newIndexes.AddRange(constraints.Indexes);
                },
                tx: tx,
                cancellationToken: cancellationToken,
                newIndexes: newIndexes,
                autoIncrementStart: column.AutoIncrementStart
            )
            .ConfigureAwait(false);
    }

    /// <summary>
    /// Drops a column if it exists in the specified table.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="schemaName">The schema name.</param>
    /// <param name="tableName">The table name.</param>
    /// <param name="columnName">The column name.</param>
    /// <param name="tx">The transaction to use, or null.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>A task that represents the asynchronous operation. The task result contains a boolean indicating whether the column was dropped.</returns>
    public override async Task<bool> DropColumnIfExistsAsync(
        IDbConnection db,
        string? schemaName,
        string tableName,
        string columnName,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        // SQLite can take the name of a missing column in an index for a text, and creates the index without complaint
        var droppedIndexes = new List<string>();
        return await AlterTableUsingRecreateTableStrategyAsync(
                db,
                schemaName,
                tableName,
                table =>
                {
                    return table.Columns.Any(x => x.ColumnName.Equals(columnName, StringComparison.OrdinalIgnoreCase));
                },
                (table, definition) =>
                {
                    definition.DropColumn(columnName);
                    droppedIndexes.AddRange(table.Indexes.Where(i => i.Uses(columnName)).Select(i => i.IndexName));
                },
                tx: tx,
                cancellationToken: cancellationToken,
                droppedIndexes: droppedIndexes
            )
            .ConfigureAwait(false);
    }

    /// <summary>
    /// Changes the data type and nullability of a column if it exists.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="schemaName">The schema name.</param>
    /// <param name="tableName">The table name.</param>
    /// <param name="columnName">The column name.</param>
    /// <param name="sqlType">The new SQL data type, including any length, precision and scale.</param>
    /// <param name="isNullable">Whether the column allows nulls afterwards.</param>
    /// <param name="tx">The transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>True if the column exists and now has the given type and nullability, otherwise false.</returns>
    /// <remarks>
    /// SQLite has no ALTER COLUMN, so the table is rebuilt with the column changed, like any other SQLite
    /// change to an existing column.
    /// </remarks>
    public override async Task<bool> AlterColumnIfExistsAsync(
        IDbConnection db,
        string? schemaName,
        string tableName,
        string columnName,
        string sqlType,
        bool isNullable,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(sqlType);

        return await AlterTableUsingRecreateTableStrategyAsync(
                db,
                schemaName,
                tableName,
                table => table.Columns.Any(c => c.ColumnName.Equals(columnName, StringComparison.OrdinalIgnoreCase)),
                (table, definition) =>
                {
                    // The table was read from the database for this call, so its columns are this call's own
                    // and can be changed in place.
                    var column = table.Columns.First(c =>
                        c.ColumnName.Equals(columnName, StringComparison.OrdinalIgnoreCase)
                    );
                    column.IsNullable = isNullable;
                    definition.AlterColumn(
                        columnName,
                        sqlType.Trim(),
                        isNullable,
                        SqlInlineColumnNullable(column, sqlType).Trim()
                    );
                },
                tx: tx,
                cancellationToken: cancellationToken
            )
            .ConfigureAwait(false);
    }
}

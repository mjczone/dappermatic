using System.Data;
using System.Text;
using MJCZone.DapperMatic.Models;

namespace MJCZone.DapperMatic.Providers.Base;

public abstract partial class DatabaseMethodsBase
{
    /// <summary>
    /// Checks if a column exists in the specified table.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="schemaName">The schema name.</param>
    /// <param name="tableName">The table name.</param>
    /// <param name="columnName">The column name.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>True if the column exists, otherwise false.</returns>
    public virtual async Task<bool> DoesColumnExistAsync(
        IDbConnection db,
        string? schemaName,
        string tableName,
        string columnName,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        return await GetColumnAsync(db, schemaName, tableName, columnName, tx, cancellationToken).ConfigureAwait(false)
            != null;
    }

    /// <summary>
    /// Creates a column if it does not already exist in the specified table.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="column">The column definition.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>True if the column was created, otherwise false.</returns>
    public virtual Task<bool> CreateColumnIfNotExistsAsync(
        IDbConnection db,
        DmColumn column,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        ArgumentNullException.ThrowIfNull(column);
        return CreateColumnWithKeysAsync(db, column, null, tx, cancellationToken);
    }

    /// <summary>
    /// Creates a column with the specified properties if it does not already exist in the specified table.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="schemaName">The schema name.</param>
    /// <param name="tableName">The table name.</param>
    /// <param name="columnName">The column name.</param>
    /// <param name="dotnetType">The .NET type of the column.</param>
    /// <param name="providerDataType">The provider-specific data type.</param>
    /// <param name="length">The length of the column.</param>
    /// <param name="precision">The precision of the column.</param>
    /// <param name="scale">The scale of the column.</param>
    /// <param name="checkExpression">The check constraint expression.</param>
    /// <param name="defaultExpression">The default value expression.</param>
    /// <param name="isNullable">Indicates if the column is nullable.</param>
    /// <param name="isPrimaryKey">Indicates if the column is a primary key.</param>
    /// <param name="isAutoIncrement">Indicates if the column is auto-incremented.</param>
    /// <param name="isUnique">Indicates if the column is unique.</param>
    /// <param name="isUnicode">Whether the column holds Unicode text. Null, the default, leaves it to the provider: SQL Server uses nvarchar, or varchar when this is false.</param>
    /// <param name="isIndexed">Indicates if the column is indexed.</param>
    /// <param name="isForeignKey">Indicates if the column is a foreign key.</param>
    /// <param name="referencedTableName">The referenced table name for foreign key.</param>
    /// <param name="referencedColumnName">The referenced column name for foreign key.</param>
    /// <param name="onDelete">The action on delete for foreign key.</param>
    /// <param name="onUpdate">The action on update for foreign key.</param>
    /// <param name="referencedSchemaName">The schema of the referenced table. Null, the default, is the table's own schema, and an empty string the database's default one. Ignored by databases without schemas.</param>
    /// <param name="generatedExpression">The expression that the database calculates the column from, for example <c>price * quantity</c>. Null, the default, for an ordinary column.</param>
    /// <param name="isStored">Whether a generated column is stored. The default, false, leaves it to the database, which calculates the column when it is read. PostgreSQL before version 18 always stores it.</param>
    /// <param name="collation">The name of the collation of the column in this database. A collation decides how text is compared and sorted. Null, the default, leaves it to the database.</param>
    /// <param name="autoIncrementStart">The first number of an auto-incremented column. Null, the default, is 1. MySQL and SQLite cannot start below 1.</param>
    /// <param name="autoIncrementStep">The difference between two numbers of an auto-incremented column. Null, the default, is 1. MySQL and SQLite ignore it.</param>
    /// <param name="comment">A text that the database keeps with the column. Null, the default, for none. SQLite ignores it.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>True if the column was created, otherwise false.</returns>
    public virtual async Task<bool> CreateColumnIfNotExistsAsync(
        IDbConnection db,
        string? schemaName,
        string tableName,
        string columnName,
        Type dotnetType,
        string? providerDataType = null,
        int? length = null,
        int? precision = null,
        int? scale = null,
        string? checkExpression = null,
        string? defaultExpression = null,
        bool isNullable = true,
        bool isPrimaryKey = false,
        bool isAutoIncrement = false,
        bool isUnique = false,
        bool? isUnicode = null,
        bool isIndexed = false,
        bool isForeignKey = false,
        string? referencedTableName = null,
        string? referencedColumnName = null,
        DmForeignKeyAction? onDelete = null,
        DmForeignKeyAction? onUpdate = null,
        string? referencedSchemaName = null,
        string? generatedExpression = null,
        bool isStored = false,
        string? collation = null,
        long? autoIncrementStart = null,
        long? autoIncrementStep = null,
        string? comment = null,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        return await CreateColumnIfNotExistsAsync(
                db,
                new DmColumn(
                    schemaName,
                    tableName,
                    columnName,
                    dotnetType,
                    providerDataType == null
                        ? null
                        : new Dictionary<DbProviderType, string> { { ProviderType, providerDataType } },
                    length,
                    precision,
                    scale,
                    isNullable,
                    isPrimaryKey,
                    isAutoIncrement,
                    isUnique,
                    isUnicode,
                    isIndexed,
                    isForeignKey,
                    referencedTableName,
                    referencedColumnName,
                    onDelete,
                    onUpdate,
                    checkExpression: checkExpression,
                    defaultExpression: defaultExpression,
                    referencedSchemaName: referencedSchemaName,
                    generatedExpression: generatedExpression,
                    isStored: isStored,
                    collations: collation == null
                        ? null
                        : new Dictionary<DbProviderType, string> { { ProviderType, collation } }
                )
                {
                    AutoIncrementStart = autoIncrementStart,
                    AutoIncrementStep = autoIncrementStep,
                    Comment = comment,
                },
                tx,
                cancellationToken
            )
            .ConfigureAwait(false);
    }

    /// <summary>
    /// Retrieves a column from the specified table.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="schemaName">The schema name.</param>
    /// <param name="tableName">The table name.</param>
    /// <param name="columnName">The column name.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The column definition if found, otherwise null.</returns>
    public virtual async Task<DmColumn?> GetColumnAsync(
        IDbConnection db,
        string? schemaName,
        string tableName,
        string columnName,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(columnName);
        return FindNamed(
            await GetColumnsAsync(db, schemaName, tableName, columnName, tx, cancellationToken).ConfigureAwait(false),
            c => c.ColumnName,
            columnName
        );
    }

    /// <summary>
    /// Retrieves the names of columns from the specified table.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="schemaName">The schema name.</param>
    /// <param name="tableName">The table name.</param>
    /// <param name="columnNameFilter">The column name filter.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>A list of column names.</returns>
    public virtual async Task<List<string>> GetColumnNamesAsync(
        IDbConnection db,
        string? schemaName,
        string tableName,
        string? columnNameFilter = null,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        var columns = await GetColumnsAsync(db, schemaName, tableName, columnNameFilter, tx, cancellationToken)
            .ConfigureAwait(false);
        return columns.Select(x => x.ColumnName).ToList();
    }

    /// <summary>
    /// Retrieves columns from the specified table.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="schemaName">The schema name.</param>
    /// <param name="tableName">The table name.</param>
    /// <param name="columnNameFilter">The column name filter.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>A list of column definitions.</returns>
    public virtual async Task<List<DmColumn>> GetColumnsAsync(
        IDbConnection db,
        string? schemaName,
        string tableName,
        string? columnNameFilter = null,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        if (string.IsNullOrWhiteSpace(tableName))
        {
            throw new ArgumentException("Table name is required.", nameof(tableName));
        }

        var table = await GetTableAsync(db, schemaName, tableName, tx, cancellationToken).ConfigureAwait(false);

        if (table == null)
        {
            return [];
        }

        return string.IsNullOrWhiteSpace(columnNameFilter)
            ? table.Columns
            : table.Columns.Where(c => c.ColumnName.IsWildcardPatternMatch(columnNameFilter)).ToList();
    }

    /// <summary>
    /// Drops a column if it exists in the specified table.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="schemaName">The schema name.</param>
    /// <param name="tableName">The table name.</param>
    /// <param name="columnName">The column name.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>True if the column was dropped, otherwise false.</returns>
    public virtual async Task<bool> DropColumnIfExistsAsync(
        IDbConnection db,
        string? schemaName,
        string tableName,
        string columnName,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        var table = await GetTableAsync(db, schemaName, tableName, tx, cancellationToken).ConfigureAwait(false);

        if (table == null)
        {
            return false;
        }

        (schemaName, tableName, columnName) = NormalizeNames(schemaName, tableName, columnName);

        var column = table.Columns.FirstOrDefault(c =>
            c.ColumnName.Equals(columnName, StringComparison.OrdinalIgnoreCase)
        );

        if (column == null)
        {
            return false;
        }

        // drop any related constraints
        if (column.IsPrimaryKey)
        {
            await DropPrimaryKeyConstraintIfExistsAsync(db, schemaName, tableName, tx, cancellationToken)
                .ConfigureAwait(false);
        }

        if (column.IsForeignKey)
        {
            await DropForeignKeyConstraintOnColumnIfExistsAsync(
                    db,
                    schemaName,
                    tableName,
                    column.ColumnName,
                    tx,
                    cancellationToken
                )
                .ConfigureAwait(false);
        }

        // Also those with other columns, which would be stricter without this one
        foreach (
            var unique in table.UniqueConstraints.Where(uc =>
                uc.Columns.Exists(c => c.ColumnName.Equals(column.ColumnName, StringComparison.OrdinalIgnoreCase))
            )
        )
        {
            await DropUniqueConstraintIfExistsAsync(
                    db,
                    schemaName,
                    tableName,
                    unique.ConstraintName,
                    tx,
                    cancellationToken
                )
                .ConfigureAwait(false);
        }

        // Also those that have the column only in an expression, in their condition or as an included column
        foreach (var index in table.Indexes.Where(i => i.Uses(column.ColumnName)))
        {
            await DropIndexIfExistsAsync(db, schemaName, tableName, index.IndexName, tx, cancellationToken)
                .ConfigureAwait(false);
        }

        await DropCheckConstraintOnColumnIfExistsAsync(db, schemaName, tableName, columnName, tx, cancellationToken)
            .ConfigureAwait(false);

        await DropDefaultConstraintOnColumnIfExistsAsync(db, schemaName, tableName, columnName, tx, cancellationToken)
            .ConfigureAwait(false);

        var sql = SqlDropColumn(schemaName, tableName, columnName);

        await ExecuteAsync(db, sql, tx: tx, cancellationToken: cancellationToken).ConfigureAwait(false);

        return true;
    }

    /// <summary>
    /// Renames a column if it exists in the specified table.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="schemaName">The schema name.</param>
    /// <param name="tableName">The table name.</param>
    /// <param name="columnName">The column name.</param>
    /// <param name="newColumnName">The new column name.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>True if the column was renamed, otherwise false.</returns>
    public virtual async Task<bool> RenameColumnIfExistsAsync(
        IDbConnection db,
        string? schemaName,
        string tableName,
        string columnName,
        string newColumnName,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(newColumnName);
        RequireSupportedName("column", newColumnName, tableName);

        if (
            !await DoesColumnExistAsync(db, schemaName, tableName, columnName, tx, cancellationToken)
                .ConfigureAwait(false)
        )
        {
            return false;
        }

        if (
            await DoesColumnExistAsync(db, schemaName, tableName, newColumnName, tx, cancellationToken)
                .ConfigureAwait(false)
        )
        {
            return false;
        }

        (schemaName, tableName, columnName) = NormalizeNames(schemaName, tableName, columnName);

        // As of version 3.25.0 released September 2018, SQLite supports renaming columns
        await ExecuteAsync(
                db,
                SqlRenameColumn(schemaName, tableName, columnName, newColumnName),
                tx: tx,
                cancellationToken: cancellationToken
            )
            .ConfigureAwait(false);

        return true;
    }

    /// <summary>
    /// Changes the data type and nullability of a column if it exists, keeping the rest of its definition.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="schemaName">The schema name.</param>
    /// <param name="tableName">The table name.</param>
    /// <param name="columnName">The column name.</param>
    /// <param name="sqlType">The new SQL data type, including any length, precision and scale.</param>
    /// <param name="isNullable">Whether the column allows nulls afterwards.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>True if the column exists and now has the given type and nullability, otherwise false.</returns>
    /// <remarks>
    /// There is no portable form of this statement, so every provider overrides it.
    /// </remarks>
    public virtual Task<bool> AlterColumnIfExistsAsync(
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
        throw new NotSupportedException($"Altering a column is not implemented for {ProviderType}.");
    }

    /// <summary>
    /// Changes the data type and nullability of a column if it exists to match a column definition, with the
    /// type rendered the same way CREATE TABLE renders it.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="column">The column definition to match.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>True if the column exists and now has the definition's type and nullability, otherwise false.</returns>
    public virtual async Task<bool> AlterColumnIfExistsAsync(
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

        if (column.GetGeneratedExpression(ProviderType) is { } expression)
        {
            var exists = await AlterGeneratedColumnIfExistsAsync(
                    db,
                    column.SchemaName,
                    column.TableName,
                    column.ColumnName,
                    expression,
                    column.IsStored,
                    column.GetGeneratedNullability(),
                    tx,
                    cancellationToken
                )
                .ConfigureAwait(false);
            if (!exists)
            {
                return false;
            }

            column = await GetSupportedColumnAsync(db, column, tx: tx, cancellationToken: cancellationToken)
                .ConfigureAwait(false);
        }

        var dbVersion = await GetDatabaseVersionAsync(db, tx, cancellationToken).ConfigureAwait(false);

        return await AlterColumnIfExistsAsync(
                db,
                column.SchemaName,
                column.TableName,
                column.ColumnName,
                SqlColumnType(column, dbVersion),
                column.IsNullable,
                tx,
                cancellationToken
            )
            .ConfigureAwait(false);
    }

    /// <summary>
    /// Creates a column if it does not already exist in the specified table, together with keys that use it.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="column">The column definition.</param>
    /// <param name="keys">A table with only the primary key, unique constraints and indexes to create, or null for those that the
    /// column itself declares.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>True if the column was created, otherwise false.</returns>
    protected async Task<bool> CreateColumnWithKeysAsync(
        IDbConnection db,
        DmColumn column,
        DmTable? keys,
        IDbTransaction? tx,
        CancellationToken cancellationToken
    )
    {
        ArgumentNullException.ThrowIfNull(column);
        if (string.IsNullOrWhiteSpace(column.TableName))
        {
            throw new ArgumentException("Table name is required", nameof(column));
        }

        if (string.IsNullOrWhiteSpace(column.ColumnName))
        {
            throw new ArgumentException("Column name is required", nameof(column));
        }

        // The names are set on the parts below, and the model can be one that DmTableFactory shares
        column = column.Copy();
        keys = keys?.Copy();
        RequireSupportedNames(new DmTable(column.SchemaName, column.TableName, [column]));

        var table = await GetTableAsync(db, column.SchemaName, column.TableName, tx, cancellationToken)
            .ConfigureAwait(false);

        if (string.IsNullOrWhiteSpace(table?.TableName))
        {
            return false;
        }

        if (table.Columns.Any(c => c.ColumnName.Equals(column.ColumnName, StringComparison.OrdinalIgnoreCase)))
        {
            return false;
        }

        var dbVersion = await GetDatabaseVersionAsync(db, tx, cancellationToken).ConfigureAwait(false);

        // attach the existing primary key constraint if it exists to ensure that it doesn't get recreated
        var tableConstraints = new DmTable(
            table.SchemaName,
            table.TableName,
            primaryKey: table.PrimaryKeyConstraint ?? keys?.PrimaryKeyConstraint,
            uniqueConstraints: [.. keys?.UniqueConstraints ?? []],
            indexes: [.. keys?.Indexes ?? []]
        );

        column = await GetSupportedColumnAsync(db, column, tx: tx, cancellationToken: cancellationToken)
            .ConfigureAwait(false);
        RequireSupportedAutoIncrement(
            new DmTable(
                table.SchemaName,
                table.TableName,
                [.. table.Columns, column],
                tableConstraints.PrimaryKeyConstraint,
                uniqueConstraints: [.. tableConstraints.UniqueConstraints],
                indexes: [.. tableConstraints.Indexes]
            ),
            column
        );
        var columnDefinitionSql = SqlInlineColumnDefinition(table, column, tableConstraints, dbVersion);

        await ExecuteAsync(
                db,
                SqlAddColumnWithKeys(column, columnDefinitionSql, tableConstraints),
                tx: tx,
                cancellationToken: cancellationToken
            )
            .ConfigureAwait(false);

        // ONLY add the primary key constraint if it didn't exist before and if it wasn't
        // already added as part of the column definition (in which case that tableConstraints.PrimaryKeyConstraint will be null)
        // will be null.
        if (tableConstraints.PrimaryKeyConstraint != null)
        {
            await CreatePrimaryKeyConstraintIfNotExistsAsync(
                    db,
                    tableConstraints.PrimaryKeyConstraint,
                    tx: tx,
                    cancellationToken: cancellationToken
                )
                .ConfigureAwait(false);
        }

        foreach (var checkConstraint in tableConstraints.CheckConstraints)
        {
            await CreateCheckConstraintIfNotExistsAsync(
                    db,
                    checkConstraint,
                    tx: tx,
                    cancellationToken: cancellationToken
                )
                .ConfigureAwait(false);
        }

        foreach (var defaultConstraint in tableConstraints.DefaultConstraints)
        {
            await CreateDefaultConstraintIfNotExistsAsync(
                    db,
                    defaultConstraint,
                    tx: tx,
                    cancellationToken: cancellationToken
                )
                .ConfigureAwait(false);
        }

        foreach (var uniqueConstraint in tableConstraints.UniqueConstraints)
        {
            await CreateUniqueConstraintIfNotExistsAsync(
                    db,
                    uniqueConstraint,
                    tx: tx,
                    cancellationToken: cancellationToken
                )
                .ConfigureAwait(false);
        }

        foreach (var foreignKeyConstraint in tableConstraints.ForeignKeyConstraints)
        {
            await CreateForeignKeyConstraintIfNotExistsAsync(
                    db,
                    foreignKeyConstraint,
                    tx: tx,
                    cancellationToken: cancellationToken
                )
                .ConfigureAwait(false);
        }

        foreach (var index in tableConstraints.Indexes)
        {
            await CreateIndexIfNotExistsAsync(db, index, tx: tx, cancellationToken: cancellationToken)
                .ConfigureAwait(false);
        }

        if (column.IsAutoIncrement)
        {
            await CompleteAutoIncrementAsync(db, table.SchemaName, table.TableName, column, tx, cancellationToken)
                .ConfigureAwait(false);
        }

        await CreateCommentsAsync(db, table.SchemaName, table.TableName, null, [column], tx, cancellationToken)
            .ConfigureAwait(false);

        return true;
    }
}

using System.Data;
using System.Runtime.CompilerServices;
using MJCZone.DapperMatic.Models;

namespace MJCZone.DapperMatic;

public static partial class DbConnectionExtensions
{
    #region IDatabaseTableMethods

    /// <summary>
    /// Checks if a table exists in the database.
    /// </summary>.
    /// <typeparam name="T">The type representing the table.</typeparam>
    /// <param name="db">The database connection.</param>
    /// <param name="tx">The transaction to use.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>True if the table exists, otherwise false.</returns>
    public static Task<bool> DoesTableExistAsync<T>(
        this IDbConnection db,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    ) => db.DoesTableExistAsync(
            typeof(T),
            tx,
            cancellationToken
        );

    /// <summary>
    /// Checks if a table exists in the database.
    /// </summary>.
    /// <param name="db">The database connection.</param>
    /// <param name="type">The type representing the table.</param>
    /// <param name="tx">The transaction to use.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>True if the table exists, otherwise false.</returns>
    public static async Task<bool> DoesTableExistAsync(
        this IDbConnection db,
        Type type,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        ArgumentNullException.ThrowIfNull(type);
        var (schemaName, tableName) = DmTableFactory.GetTableName(type);
        return await Database(db)
            .DoesTableExistAsync(db, schemaName, tableName, tx, cancellationToken)
            .ConfigureAwait(false);
    }

    /// <summary>
    /// Checks if a table exists in the database.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="schemaName">The schema name.</param>
    /// <param name="tableName">The table name.</param>
    /// <param name="tx">The transaction to use.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>True if the table exists, otherwise false.</returns>
    public static async Task<bool> DoesTableExistAsync(
        this IDbConnection db,
        string? schemaName,
        string tableName,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        return await Database(db)
            .DoesTableExistAsync(db, schemaName, tableName, tx, cancellationToken)
            .ConfigureAwait(false);
    }

    /// <summary>
    /// Creates tables if they do not exist.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="tables">The table type definitions.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>A task that represents the asynchronous operation.</returns>
    public static async Task CreateTablesIfNotExistsAsync(
        this IDbConnection db,
        IEnumerable<Type> tables,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        var tableDefs = tables.Select(t => DmTableFactory.GetTable(t)).ToArray();
        await Database(db).CreateTablesIfNotExistsAsync(db, tableDefs, tx, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// Creates tables if they do not exist.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="tables">The table definitions.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>A task that represents the asynchronous operation.</returns>
    public static async Task CreateTablesIfNotExistsAsync(
        this IDbConnection db,
        IEnumerable<DmTable> tables,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        await Database(db).CreateTablesIfNotExistsAsync(db, [.. tables], tx, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// Creates a table if it does not exist.
    /// </summary>
    /// <typeparam name="T">The type representing the table.</typeparam>
    /// <param name="db">The database connection.</param>
    /// <param name="tx">The transaction to use.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>True if the table was created, otherwise false.</returns>
    public static Task<bool> CreateTableIfNotExistsAsync<T>(
        this IDbConnection db,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    ) => db.CreateTableIfNotExistsAsync(
            typeof(T),
            tx,
            cancellationToken
        );

    /// <summary>
    /// Creates a table if it does not exist.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="type">The type representing the table.</param>
    /// <param name="tx">The transaction to use.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>True if the table was created, otherwise false.</returns>
    public static async Task<bool> CreateTableIfNotExistsAsync(
        this IDbConnection db,
        Type type,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        ArgumentNullException.ThrowIfNull(type);
        var table = DmTableFactory.GetTable(type);
        return await Database(db).CreateTableIfNotExistsAsync(db, table, tx, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// Creates a table if it does not exist.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="table">The table definition.</param>
    /// <param name="tx">The transaction to use.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>True if the table was created, otherwise false.</returns>
    public static async Task<bool> CreateTableIfNotExistsAsync(
        this IDbConnection db,
        DmTable table,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        return await Database(db).CreateTableIfNotExistsAsync(db, table, tx, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// Creates a table if it does not exist.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="schemaName">The schema name.</param>
    /// <param name="tableName">The table name.</param>
    /// <param name="columns">The columns of the table.</param>
    /// <param name="primaryKey">The primary key constraint.</param>
    /// <param name="checkConstraints">The check constraints.</param>
    /// <param name="defaultConstraints">The default constraints.</param>
    /// <param name="uniqueConstraints">The unique constraints.</param>
    /// <param name="foreignKeyConstraints">The foreign key constraints.</param>
    /// <param name="indexes">The indexes.</param>
    /// <param name="comment">A text that the database keeps with the table. Null, the default, for none. SQLite ignores it.</param>
    /// <param name="tx">The transaction to use.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>True if the table was created, otherwise false.</returns>
    public static async Task<bool> CreateTableIfNotExistsAsync(
        this IDbConnection db,
        string? schemaName,
        string tableName,
        DmColumn[] columns,
        DmPrimaryKeyConstraint? primaryKey = null,
        DmCheckConstraint[]? checkConstraints = null,
        DmDefaultConstraint[]? defaultConstraints = null,
        DmUniqueConstraint[]? uniqueConstraints = null,
        DmForeignKeyConstraint[]? foreignKeyConstraints = null,
        DmIndex[]? indexes = null,
        string? comment = null,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        return await Database(db)
            .CreateTableIfNotExistsAsync(
                db,
                schemaName,
                tableName,
                columns,
                primaryKey,
                checkConstraints,
                defaultConstraints,
                uniqueConstraints,
                foreignKeyConstraints,
                indexes,
                comment,
                tx,
                cancellationToken
            )
            .ConfigureAwait(false);
    }

    /// <summary>
    /// Gets the table definition.
    /// </summary>
    /// <typeparam name="T">The type representing the table.</typeparam>
    /// <param name="db">The database connection.</param>
    /// <param name="tx">The transaction to use.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The table definition.</returns>
    public static Task<DmTable?> GetTableAsync<T>(
        this IDbConnection db,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    ) => db.GetTableAsync(
            typeof(T),
            tx,
            cancellationToken
        );

    /// <summary>
    /// Gets the table definition.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="type">The type representing the table.</param>
    /// <param name="tx">The transaction to use.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The table definition.</returns>
    public static async Task<DmTable?> GetTableAsync(
        this IDbConnection db,
        Type type,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        ArgumentNullException.ThrowIfNull(type);
        var (schemaName, tableName) = DmTableFactory.GetTableName(type);
        return await db.GetTableAsync(schemaName, tableName, tx, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// Gets the table definition.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="schemaName">The schema name.</param>
    /// <param name="tableName">The table name.</param>
    /// <param name="tx">The transaction to use.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The table definition.</returns>
    public static async Task<DmTable?> GetTableAsync(
        this IDbConnection db,
        string? schemaName,
        string tableName,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        var methods = Database(db);
        var table = await methods.GetTableAsync(db, schemaName, tableName, tx, cancellationToken).ConfigureAwait(false);
        if (table is not null)
        {
            await methods
                .ReadProviderElementsAsync(db, schemaName, [table], tx, cancellationToken)
                .ConfigureAwait(false);
        }

        return table;
    }

    /// <summary>
    /// Gets the list of table definitions.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="schemaName">The schema name.</param>
    /// <param name="tableNameFilter">The table name filter.</param>
    /// <param name="tx">The transaction to use.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The list of table definitions.</returns>
    public static async Task<List<DmTable>> GetTablesAsync(
        this IDbConnection db,
        string? schemaName,
        string? tableNameFilter = null,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        var methods = Database(db);
        var tables = await methods
            .GetTablesAsync(db, schemaName, tableNameFilter, tx, cancellationToken)
            .ConfigureAwait(false);
        await methods.ReadProviderElementsAsync(db, schemaName, tables, tx, cancellationToken).ConfigureAwait(false);
        return tables;
    }

    /// <summary>
    /// Gets the list of table names.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="schemaName">The schema name.</param>
    /// <param name="tableNameFilter">The table name filter.</param>
    /// <param name="tx">The transaction to use.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The list of table names.</returns>
    public static async Task<List<string>> GetTableNamesAsync(
        this IDbConnection db,
        string? schemaName,
        string? tableNameFilter = null,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        return await Database(db)
            .GetTableNamesAsync(db, schemaName, tableNameFilter, tx, cancellationToken)
            .ConfigureAwait(false);
    }

    /// <summary>
    /// Drops a table if it exists.
    /// </summary>
    /// <typeparam name="T">The type representing the table.</typeparam>
    /// <param name="db">The database connection.</param>
    /// <param name="tx">The transaction to use.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>True if the table was dropped, otherwise false.</returns>
    public static Task<bool> DropTableIfExistsAsync<T>(
        this IDbConnection db,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    ) => db.DropTableIfExistsAsync(
            typeof(T),
            tx,
            cancellationToken
        );

    /// <summary>
    /// Drops a table if it exists.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="type">The type representing the table.</param>
    /// <param name="tx">The transaction to use.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>True if the table was dropped, otherwise false.</returns>
    public static async Task<bool> DropTableIfExistsAsync(
        this IDbConnection db,
        Type type,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        ArgumentNullException.ThrowIfNull(type);
        var (schemaName, tableName) = DmTableFactory.GetTableName(type);
        return await Database(db)
            .DropTableIfExistsAsync(db, schemaName, tableName, tx, cancellationToken)
            .ConfigureAwait(false);
    }

    /// <summary>
    /// Drops a table if it exists.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="schemaName">The schema name.</param>
    /// <param name="tableName">The table name.</param>
    /// <param name="tx">The transaction to use.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>True if the table was dropped, otherwise false.</returns>
    public static async Task<bool> DropTableIfExistsAsync(
        this IDbConnection db,
        string? schemaName,
        string tableName,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        return await Database(db)
            .DropTableIfExistsAsync(db, schemaName, tableName, tx, cancellationToken)
            .ConfigureAwait(false);
    }

    /// <summary>
    /// Renames a table if it exists.
    /// </summary>
    /// <typeparam name="T">The type representing the table.</typeparam>
    /// <param name="db">The database connection.</param>
    /// <param name="oldTableName">The old table name.</param>
    /// <param name="tx">The transaction to use.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>True if the table was renamed, otherwise false.</returns>
    public static Task<bool> RenameTableIfExistsAsync<T>(
        this IDbConnection db,
        string oldTableName,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    ) => db.RenameTableIfExistsAsync(
            typeof(T),
            oldTableName,
            tx,
            cancellationToken
        );

    /// <summary>
    /// Renames a table if it exists.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="type">The type representing the table.</param>
    /// <param name="oldTableName">The old table name.</param>
    /// <param name="tx">The transaction to use.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>True if the table was renamed, otherwise false.</returns>
    public static async Task<bool> RenameTableIfExistsAsync(
        this IDbConnection db,
        Type type,
        string oldTableName,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        ArgumentNullException.ThrowIfNull(type);
        var (schemaName, tableName) = DmTableFactory.GetTableName(type);
        return await Database(db)
            .RenameTableIfExistsAsync(db, schemaName, oldTableName, tableName, tx, cancellationToken)
            .ConfigureAwait(false);
    }

    /// <summary>
    /// Renames a table if it exists.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="schemaName">The schema name.</param>
    /// <param name="tableName">The table name.</param>
    /// <param name="newTableName">The new table name.</param>
    /// <param name="tx">The transaction to use.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>True if the table was renamed, otherwise false.</returns>
    public static async Task<bool> RenameTableIfExistsAsync(
        this IDbConnection db,
        string? schemaName,
        string tableName,
        string newTableName,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        return await Database(db)
            .RenameTableIfExistsAsync(db, schemaName, tableName, newTableName, tx, cancellationToken)
            .ConfigureAwait(false);
    }

    /// <summary>
    /// Truncates a table if it exists.
    /// </summary>
    /// <typeparam name="T">The type representing the table.</typeparam>
    /// <param name="db">The database connection.</param>
    /// <param name="tx">The transaction to use.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>True if the table was truncated, otherwise false.</returns>
    public static Task<bool> TruncateTableIfExistsAsync<T>(
        this IDbConnection db,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    ) => db.TruncateTableIfExistsAsync(
            typeof(T),
            tx,
            cancellationToken
        );

    /// <summary>
    /// Truncates a table if it exists.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="type">The type representing the table.</param>
    /// <param name="tx">The transaction to use.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>True if the table was truncated, otherwise false.</returns>
    public static async Task<bool> TruncateTableIfExistsAsync(
        this IDbConnection db,
        Type type,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        ArgumentNullException.ThrowIfNull(type);
        var (schemaName, tableName) = DmTableFactory.GetTableName(type);
        return await Database(db)
            .TruncateTableIfExistsAsync(db, schemaName, tableName, tx, cancellationToken)
            .ConfigureAwait(false);
    }

    /// <summary>
    /// Truncates a table if it exists.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="schemaName">The schema name.</param>
    /// <param name="tableName">The table name.</param>
    /// <param name="tx">The transaction to use.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>True if the table was truncated, otherwise false.</returns>
    public static async Task<bool> TruncateTableIfExistsAsync(
        this IDbConnection db,
        string? schemaName,
        string tableName,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        return await Database(db)
            .TruncateTableIfExistsAsync(db, schemaName, tableName, tx, cancellationToken)
            .ConfigureAwait(false);
    }

    /// <summary>
    /// Changes the comment of a table if the table exists.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="schemaName">The schema name.</param>
    /// <param name="tableName">The table name.</param>
    /// <param name="comment">The new comment, or null or an empty text to remove it.</param>
    /// <param name="tx">The transaction to use, or null.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>True if the table exists and now has the comment, otherwise false. Always false on SQLite, which has no comments.</returns>
    [OverloadResolutionPriority(1)]
    public static async Task<bool> AlterTableCommentIfExistsAsync(
        this IDbConnection db,
        string? schemaName,
        string tableName,
        string? comment,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        return await Database(db)
            .AlterTableCommentIfExistsAsync(db, schemaName, tableName, comment, tx, cancellationToken)
            .ConfigureAwait(false);
    }

    /// <summary>
    /// Changes the comment of a table if the table exists.
    /// </summary>
    /// <typeparam name="T">The type representing the table.</typeparam>
    /// <param name="db">The database connection.</param>
    /// <param name="comment">The new comment, or null or an empty text to remove it.</param>
    /// <param name="tx">The transaction to use, or null.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>True if the table exists and now has the comment, otherwise false. Always false on SQLite, which has no comments.</returns>
    public static Task<bool> AlterTableCommentIfExistsAsync<T>(
        this IDbConnection db,
        string? comment,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    ) => db.AlterTableCommentIfExistsAsync(typeof(T), comment, tx, cancellationToken);

    /// <summary>
    /// Changes the comment of a table if the table exists.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="type">The type representing the table.</param>
    /// <param name="comment">The new comment, or null or an empty text to remove it.</param>
    /// <param name="tx">The transaction to use, or null.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>True if the table exists and now has the comment, otherwise false. Always false on SQLite, which has no comments.</returns>
    public static async Task<bool> AlterTableCommentIfExistsAsync(
        this IDbConnection db,
        Type type,
        string? comment,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        ArgumentNullException.ThrowIfNull(type);
        var (schemaName, tableName) = DmTableFactory.GetTableName(type);
        return await Database(db)
            .AlterTableCommentIfExistsAsync(db, schemaName, tableName, comment, tx, cancellationToken)
            .ConfigureAwait(false);
    }

    /// <summary>
    /// Determines whether the database keeps comments of tables and columns.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <returns>True if it does; otherwise, false.</returns>
    public static bool SupportsComments(this IDbConnection db)
    {
        return Database(db).SupportsComments;
    }

    #endregion // IDatabaseTableMethods
}

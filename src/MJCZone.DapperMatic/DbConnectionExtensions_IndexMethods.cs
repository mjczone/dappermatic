using System.Data;
using System.Linq.Expressions;
using System.Runtime.CompilerServices;
using MJCZone.DapperMatic.Models;

namespace MJCZone.DapperMatic;

public static partial class DbConnectionExtensions
{
    #region IDatabaseIndexMethods

    /// <summary>
    /// Checks if an index exists on a specified column.
    /// </summary>
    /// <typeparam name="T">The type representing the table.</typeparam>
    /// <param name="db">The database connection.</param>
    /// <param name="columnName">The column name.</param>
    /// <param name="tx">The transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>True if the index exists, otherwise false.</returns>
    public static Task<bool> DoesIndexExistOnColumnAsync<T>(
        this IDbConnection db,
        string columnName,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    ) => db.DoesIndexExistOnColumnAsync(
            typeof(T),
            columnName,
            tx,
            cancellationToken
        );

    /// <summary>
    /// Checks if an index exists on a specified column.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="type">The type representing the table.</param>
    /// <param name="columnName">The column name.</param>
    /// <param name="tx">The transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>True if the index exists, otherwise false.</returns>
    public static async Task<bool> DoesIndexExistOnColumnAsync(
        this IDbConnection db,
        Type type,
        string columnName,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        ArgumentNullException.ThrowIfNull(type);
        var (schemaName, tableName) = DmTableFactory.GetTableName(type);
        return await Database(db)
            .DoesIndexExistOnColumnAsync(db, schemaName, tableName, columnName, tx, cancellationToken)
            .ConfigureAwait(false);
    }

    /// <summary>
    /// Checks if an index exists on a specified column.
    /// </summary>
    /// <typeparam name="T">The type representing the table.</typeparam>
    /// <param name="db">The database connection.</param>
    /// <param name="columnExpression">An expression representing the column.</param>
    /// <param name="tx">The transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>True if the index exists, otherwise false.</returns>
    public static async Task<bool> DoesIndexExistOnColumnAsync<T>(
        this IDbConnection db,
        Expression<Func<T, object>> columnExpression,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        var (schemaName, tableName) = DmTableFactory.GetTableName(typeof(T));
        return await Database(db)
            .DoesIndexExistOnColumnAsync(
                db,
                schemaName,
                tableName,
                DmTableFactory.GetColumnName(columnExpression),
                tx,
                cancellationToken
            )
            .ConfigureAwait(false);
    }

    /// <summary>
    /// Checks if an index exists on a specified column.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="schemaName">The schema name.</param>
    /// <param name="tableName">The table name.</param>
    /// <param name="columnName">The column name.</param>
    /// <param name="tx">The transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>True if the index exists, otherwise false.</returns>
    public static async Task<bool> DoesIndexExistOnColumnAsync(
        this IDbConnection db,
        string? schemaName,
        string tableName,
        string columnName,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        return await Database(db)
            .DoesIndexExistOnColumnAsync(db, schemaName, tableName, columnName, tx, cancellationToken)
            .ConfigureAwait(false);
    }

    /// <summary>
    /// Checks if an index exists.
    /// </summary>
    /// <typeparam name="T">The type representing the table.</typeparam>
    /// <param name="db">The database connection.</param>
    /// <param name="indexName">The index name.</param>
    /// <param name="tx">The transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>True if the index exists, otherwise false.</returns>
    public static Task<bool> DoesIndexExistAsync<T>(
        this IDbConnection db,
        string indexName,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    ) => db.DoesIndexExistAsync(
            typeof(T),
            indexName,
            tx,
            cancellationToken
        );

    /// <summary>
    /// Checks if an index exists.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="type">The type representing the table.</param>
    /// <param name="indexName">The index name.</param>
    /// <param name="tx">The transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>True if the index exists, otherwise false.</returns>
    public static async Task<bool> DoesIndexExistAsync(
        this IDbConnection db,
        Type type,
        string indexName,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        ArgumentNullException.ThrowIfNull(type);
        var (schemaName, tableName) = DmTableFactory.GetTableName(type);
        return await Database(db)
            .DoesIndexExistAsync(db, schemaName, tableName, indexName, tx, cancellationToken)
            .ConfigureAwait(false);
    }

    /// <summary>
    /// Checks if an index exists.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="schemaName">The schema name.</param>
    /// <param name="tableName">The table name.</param>
    /// <param name="indexName">The index name.</param>
    /// <param name="tx">The transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>True if the index exists, otherwise false.</returns>
    public static async Task<bool> DoesIndexExistAsync(
        this IDbConnection db,
        string? schemaName,
        string tableName,
        string indexName,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        return await Database(db)
            .DoesIndexExistAsync(db, schemaName, tableName, indexName, tx, cancellationToken)
            .ConfigureAwait(false);
    }

    /// <summary>
    /// Creates an index if it does not exist.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="index">The index constraint.</param>
    /// <param name="tx">The transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>True if the index was created, otherwise false.</returns>
    public static async Task<bool> CreateIndexIfNotExistsAsync(
        this IDbConnection db,
        DmIndex index,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        return await Database(db).CreateIndexIfNotExistsAsync(db, index, tx, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// Creates an index if it does not exist.
    /// </summary>
    /// <typeparam name="T">The type representing the table.</typeparam>
    /// <param name="db">The database connection.</param>
    /// <param name="indexName">The index name.</param>
    /// <param name="columns">
    /// The keys: columns, or expressions such as <c>lower(email)</c>; see <see cref="DmOrderedColumn.FromExpression"/>.
    /// PostgreSQL, SQLite and MySQL 8.0.13 and later support expressions. On SQL Server, MariaDB and earlier versions of
    /// MySQL, DapperMatic does not create an index with an expression.
    /// </param>
    /// <param name="isUnique">Whether the index is unique.</param>
    /// <param name="includedColumns">
    /// The columns to store besides the keys. PostgreSQL and SQL Server support this. On MySQL, MariaDB and SQLite,
    /// DapperMatic creates the index without them. It finds the same rows.
    /// </param>
    /// <param name="condition">
    /// The condition that a row must meet to be in the index, such as <c>deleted_at IS NULL</c>. PostgreSQL, SQL Server and
    /// SQLite support this. On MySQL and MariaDB, DapperMatic creates an index that is not unique without the condition,
    /// and does not create a unique index, because it would refuse valid rows.
    /// </param>
    /// <param name="tx">The transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>True if the index was created, otherwise false.</returns>
    public static Task<bool> CreateIndexIfNotExistsAsync<T>(
        this IDbConnection db,
        string indexName,
        DmOrderedColumn[] columns,
        bool isUnique = false,
        string[]? includedColumns = null,
        string? condition = null,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    ) =>
        db.CreateIndexIfNotExistsAsync(
            typeof(T),
            indexName,
            columns,
            isUnique,
            includedColumns,
            condition,
            tx,
            cancellationToken
        );

    /// <summary>
    /// Creates an index if it does not exist.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="type">The type representing the table.</param>
    /// <param name="indexName">The index name.</param>
    /// <param name="columns">
    /// The keys: columns, or expressions such as <c>lower(email)</c>; see <see cref="DmOrderedColumn.FromExpression"/>.
    /// PostgreSQL, SQLite and MySQL 8.0.13 and later support expressions. On SQL Server, MariaDB and earlier versions of
    /// MySQL, DapperMatic does not create an index with an expression.
    /// </param>
    /// <param name="isUnique">Whether the index is unique.</param>
    /// <param name="includedColumns">
    /// The columns to store besides the keys. PostgreSQL and SQL Server support this. On MySQL, MariaDB and SQLite,
    /// DapperMatic creates the index without them. It finds the same rows.
    /// </param>
    /// <param name="condition">
    /// The condition that a row must meet to be in the index, such as <c>deleted_at IS NULL</c>. PostgreSQL, SQL Server and
    /// SQLite support this. On MySQL and MariaDB, DapperMatic creates an index that is not unique without the condition,
    /// and does not create a unique index, because it would refuse valid rows.
    /// </param>
    /// <param name="tx">The transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>True if the index was created, otherwise false.</returns>
    public static async Task<bool> CreateIndexIfNotExistsAsync(
        this IDbConnection db,
        Type type,
        string indexName,
        DmOrderedColumn[] columns,
        bool isUnique = false,
        string[]? includedColumns = null,
        string? condition = null,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        ArgumentNullException.ThrowIfNull(type);
        var (schemaName, tableName) = DmTableFactory.GetTableName(type);
        return await Database(db)
            .CreateIndexIfNotExistsAsync(
                db,
                schemaName,
                tableName,
                indexName,
                columns,
                isUnique,
                includedColumns,
                condition,
                tx,
                cancellationToken
            )
            .ConfigureAwait(false);
    }

    /// <summary>
    /// Creates an index if it does not exist.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="schemaName">The schema name.</param>
    /// <param name="tableName">The table name.</param>
    /// <param name="indexName">The index name.</param>
    /// <param name="columns">
    /// The keys: columns, or expressions such as <c>lower(email)</c>; see <see cref="DmOrderedColumn.FromExpression"/>.
    /// PostgreSQL, SQLite and MySQL 8.0.13 and later support expressions. On SQL Server, MariaDB and earlier versions of
    /// MySQL, DapperMatic does not create an index with an expression.
    /// </param>
    /// <param name="isUnique">Whether the index is unique.</param>
    /// <param name="includedColumns">
    /// The columns to store besides the keys. PostgreSQL and SQL Server support this. On MySQL, MariaDB and SQLite,
    /// DapperMatic creates the index without them. It finds the same rows.
    /// </param>
    /// <param name="condition">
    /// The condition that a row must meet to be in the index, such as <c>deleted_at IS NULL</c>. PostgreSQL, SQL Server and
    /// SQLite support this. On MySQL and MariaDB, DapperMatic creates an index that is not unique without the condition,
    /// and does not create a unique index, because it would refuse valid rows.
    /// </param>
    /// <param name="tx">The transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>True if the index was created, otherwise false.</returns>
    public static async Task<bool> CreateIndexIfNotExistsAsync(
        this IDbConnection db,
        string? schemaName,
        string tableName,
        string indexName,
        DmOrderedColumn[] columns,
        bool isUnique = false,
        string[]? includedColumns = null,
        string? condition = null,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        return await Database(db)
            .CreateIndexIfNotExistsAsync(
                db,
                schemaName,
                tableName,
                indexName,
                columns,
                isUnique,
                includedColumns,
                condition,
                tx,
                cancellationToken
            )
            .ConfigureAwait(false);
    }

    /// <summary>
    /// Replaces an index with another one of the same name, if it exists. If the database refuses the new index, the old one
    /// stays.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="index">The new definition of the index.</param>
    /// <param name="tx">The transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>
    /// True if the index was replaced. False if it does not exist, or if the database does not support the new index.
    /// </returns>
    public static async Task<bool> AlterIndexIfExistsAsync(
        this IDbConnection db,
        DmIndex index,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        return await Database(db).AlterIndexIfExistsAsync(db, index, tx, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// Replaces an index with another one of the same name, if it exists. If the database refuses the new index, the old one
    /// stays.
    /// </summary>
    /// <typeparam name="T">The type representing the table.</typeparam>
    /// <param name="db">The database connection.</param>
    /// <param name="indexName">The index name.</param>
    /// <param name="columns">
    /// The keys: columns, or expressions such as <c>lower(email)</c>; see <see cref="DmOrderedColumn.FromExpression"/>.
    /// PostgreSQL, SQLite and MySQL 8.0.13 and later support expressions. On SQL Server, MariaDB and earlier versions of
    /// MySQL, DapperMatic does not create an index with an expression.
    /// </param>
    /// <param name="isUnique">Whether the index is unique.</param>
    /// <param name="includedColumns">
    /// The columns to store besides the keys. PostgreSQL and SQL Server support this. On MySQL, MariaDB and SQLite,
    /// DapperMatic creates the index without them. It finds the same rows.
    /// </param>
    /// <param name="condition">
    /// The condition that a row must meet to be in the index, such as <c>deleted_at IS NULL</c>. PostgreSQL, SQL Server and
    /// SQLite support this. On MySQL and MariaDB, DapperMatic creates an index that is not unique without the condition,
    /// and does not create a unique index, because it would refuse valid rows.
    /// </param>
    /// <param name="tx">The transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>
    /// True if the index was replaced. False if it does not exist, or if the database does not support the new index.
    /// </returns>
    public static Task<bool> AlterIndexIfExistsAsync<T>(
        this IDbConnection db,
        string indexName,
        DmOrderedColumn[] columns,
        bool isUnique = false,
        string[]? includedColumns = null,
        string? condition = null,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    ) =>
        db.AlterIndexIfExistsAsync(
            typeof(T),
            indexName,
            columns,
            isUnique,
            includedColumns,
            condition,
            tx,
            cancellationToken
        );

    /// <summary>
    /// Replaces an index with another one of the same name, if it exists. If the database refuses the new index, the old one
    /// stays.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="type">The type representing the table.</param>
    /// <param name="indexName">The index name.</param>
    /// <param name="columns">
    /// The keys: columns, or expressions such as <c>lower(email)</c>; see <see cref="DmOrderedColumn.FromExpression"/>.
    /// PostgreSQL, SQLite and MySQL 8.0.13 and later support expressions. On SQL Server, MariaDB and earlier versions of
    /// MySQL, DapperMatic does not create an index with an expression.
    /// </param>
    /// <param name="isUnique">Whether the index is unique.</param>
    /// <param name="includedColumns">
    /// The columns to store besides the keys. PostgreSQL and SQL Server support this. On MySQL, MariaDB and SQLite,
    /// DapperMatic creates the index without them. It finds the same rows.
    /// </param>
    /// <param name="condition">
    /// The condition that a row must meet to be in the index, such as <c>deleted_at IS NULL</c>. PostgreSQL, SQL Server and
    /// SQLite support this. On MySQL and MariaDB, DapperMatic creates an index that is not unique without the condition,
    /// and does not create a unique index, because it would refuse valid rows.
    /// </param>
    /// <param name="tx">The transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>
    /// True if the index was replaced. False if it does not exist, or if the database does not support the new index.
    /// </returns>
    public static async Task<bool> AlterIndexIfExistsAsync(
        this IDbConnection db,
        Type type,
        string indexName,
        DmOrderedColumn[] columns,
        bool isUnique = false,
        string[]? includedColumns = null,
        string? condition = null,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        ArgumentNullException.ThrowIfNull(type);
        var (schemaName, tableName) = DmTableFactory.GetTableName(type);
        return await Database(db)
            .AlterIndexIfExistsAsync(
                db,
                schemaName,
                tableName,
                indexName,
                columns,
                isUnique,
                includedColumns,
                condition,
                tx,
                cancellationToken
            )
            .ConfigureAwait(false);
    }

    /// <summary>
    /// Replaces an index with another one of the same name, if it exists. If the database refuses the new index, the old one
    /// stays.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="schemaName">The schema name.</param>
    /// <param name="tableName">The table name.</param>
    /// <param name="indexName">The index name.</param>
    /// <param name="columns">
    /// The keys: columns, or expressions such as <c>lower(email)</c>; see <see cref="DmOrderedColumn.FromExpression"/>.
    /// PostgreSQL, SQLite and MySQL 8.0.13 and later support expressions. On SQL Server, MariaDB and earlier versions of
    /// MySQL, DapperMatic does not create an index with an expression.
    /// </param>
    /// <param name="isUnique">Whether the index is unique.</param>
    /// <param name="includedColumns">
    /// The columns to store besides the keys. PostgreSQL and SQL Server support this. On MySQL, MariaDB and SQLite,
    /// DapperMatic creates the index without them. It finds the same rows.
    /// </param>
    /// <param name="condition">
    /// The condition that a row must meet to be in the index, such as <c>deleted_at IS NULL</c>. PostgreSQL, SQL Server and
    /// SQLite support this. On MySQL and MariaDB, DapperMatic creates an index that is not unique without the condition,
    /// and does not create a unique index, because it would refuse valid rows.
    /// </param>
    /// <param name="tx">The transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>
    /// True if the index was replaced. False if it does not exist, or if the database does not support the new index.
    /// </returns>
    public static async Task<bool> AlterIndexIfExistsAsync(
        this IDbConnection db,
        string? schemaName,
        string tableName,
        string indexName,
        DmOrderedColumn[] columns,
        bool isUnique = false,
        string[]? includedColumns = null,
        string? condition = null,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        return await Database(db)
            .AlterIndexIfExistsAsync(
                db,
                schemaName,
                tableName,
                indexName,
                columns,
                isUnique,
                includedColumns,
                condition,
                tx,
                cancellationToken
            )
            .ConfigureAwait(false);
    }

    /// <summary>
    /// Gets the indexes on a specified column.
    /// </summary>
    /// <typeparam name="T">The type representing the table.</typeparam>
    /// <param name="db">The database connection.</param>
    /// <param name="columnName">The column name.</param>
    /// <param name="tx">The transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>A list of indexes on the column.</returns>
    public static Task<List<DmIndex>> GetIndexesOnColumnAsync<T>(
        this IDbConnection db,
        string columnName,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    ) => db.GetIndexesOnColumnAsync(
            typeof(T),
            columnName,
            tx,
            cancellationToken
        );

    /// <summary>
    /// Gets the indexes on a specified column.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="type">The type representing the table.</param>
    /// <param name="columnName">The column name.</param>
    /// <param name="tx">The transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>A list of indexes on the column.</returns>
    public static async Task<List<DmIndex>> GetIndexesOnColumnAsync(
        this IDbConnection db,
        Type type,
        string columnName,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        ArgumentNullException.ThrowIfNull(type);
        var (schemaName, tableName) = DmTableFactory.GetTableName(type);
        return await Database(db)
            .GetIndexesOnColumnAsync(db, schemaName, tableName, columnName, tx, cancellationToken)
            .ConfigureAwait(false);
    }

    /// <summary>
    /// Gets the indexes on a specified column.
    /// </summary>
    /// <typeparam name="T">The type representing the table.</typeparam>
    /// <param name="db">The database connection.</param>
    /// <param name="columnExpression">An expression representing the column.</param>
    /// <param name="tx">The transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>A list of indexes on the column.</returns>
    public static async Task<List<DmIndex>> GetIndexesOnColumnAsync<T>(
        this IDbConnection db,
        Expression<Func<T, object>> columnExpression,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        var (schemaName, tableName) = DmTableFactory.GetTableName(typeof(T));
        return await Database(db)
            .GetIndexesOnColumnAsync(
                db,
                schemaName,
                tableName,
                DmTableFactory.GetColumnName(columnExpression),
                tx,
                cancellationToken
            )
            .ConfigureAwait(false);
    }

    /// <summary>
    /// Gets the indexes on a specified column.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="schemaName">The schema name.</param>
    /// <param name="tableName">The table name.</param>
    /// <param name="columnName">The column name.</param>
    /// <param name="tx">The transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>A list of indexes on the column.</returns>
    public static async Task<List<DmIndex>> GetIndexesOnColumnAsync(
        this IDbConnection db,
        string? schemaName,
        string tableName,
        string columnName,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        return await Database(db)
            .GetIndexesOnColumnAsync(db, schemaName, tableName, columnName, tx, cancellationToken)
            .ConfigureAwait(false);
    }

    /// <summary>
    /// Gets a specified index.
    /// </summary>
    /// <typeparam name="T">The type representing the table.</typeparam>
    /// <param name="db">The database connection.</param>
    /// <param name="indexName">The index name.</param>
    /// <param name="tx">The transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The index if found, otherwise null.</returns>
    public static Task<DmIndex?> GetIndexAsync<T>(
        this IDbConnection db,
        string indexName,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    ) => db.GetIndexAsync(
            typeof(T),
            indexName,
            tx,
            cancellationToken
        );

    /// <summary>
    /// Gets a specified index.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="type">The type representing the table.</param>
    /// <param name="indexName">The index name.</param>
    /// <param name="tx">The transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The index if found, otherwise null.</returns>
    public static async Task<DmIndex?> GetIndexAsync(
        this IDbConnection db,
        Type type,
        string indexName,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        ArgumentNullException.ThrowIfNull(type);
        var (schemaName, tableName) = DmTableFactory.GetTableName(type);
        return await Database(db)
            .GetIndexAsync(db, schemaName, tableName, indexName, tx, cancellationToken)
            .ConfigureAwait(false);
    }

    /// <summary>
    /// Gets a specified index.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="schemaName">The schema name.</param>
    /// <param name="tableName">The table name.</param>
    /// <param name="indexName">The index name.</param>
    /// <param name="tx">The transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The index if found, otherwise null.</returns>
    public static async Task<DmIndex?> GetIndexAsync(
        this IDbConnection db,
        string? schemaName,
        string tableName,
        string indexName,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        return await Database(db)
            .GetIndexAsync(db, schemaName, tableName, indexName, tx, cancellationToken)
            .ConfigureAwait(false);
    }

    /// <summary>
    /// Gets the indexes on a specified table.
    /// </summary>
    /// <typeparam name="T">The type representing the table.</typeparam>
    /// <param name="db">The database connection.</param>
    /// <param name="indexNameFilter">The index name filter.</param>
    /// <param name="tx">The transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>A list of indexes on the table.</returns>
    public static Task<List<DmIndex>> GetIndexesAsync<T>(
        this IDbConnection db,
        string? indexNameFilter = null,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    ) => db.GetIndexesAsync(
            typeof(T),
            indexNameFilter,
            tx,
            cancellationToken
        );

    /// <summary>
    /// Gets the indexes on a specified table.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="type">The type representing the table.</param>
    /// <param name="indexNameFilter">The index name filter.</param>
    /// <param name="tx">The transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>A list of indexes on the table.</returns>
    public static async Task<List<DmIndex>> GetIndexesAsync(
        this IDbConnection db,
        Type type,
        string? indexNameFilter = null,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        ArgumentNullException.ThrowIfNull(type);
        var (schemaName, tableName) = DmTableFactory.GetTableName(type);
        return await Database(db)
            .GetIndexesAsync(db, schemaName, tableName, indexNameFilter, tx, cancellationToken)
            .ConfigureAwait(false);
    }

    /// <summary>
    /// Gets the indexes on a specified table.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="schemaName">The schema name.</param>
    /// <param name="tableName">The table name.</param>
    /// <param name="indexNameFilter">The index name filter.</param>
    /// <param name="tx">The transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>A list of indexes on the table.</returns>
    // Ahead of the (Type, filter) overload, so that GetIndexesAsync(null, "table") stays this one.
    [OverloadResolutionPriority(1)]
    public static async Task<List<DmIndex>> GetIndexesAsync(
        this IDbConnection db,
        string? schemaName,
        string tableName,
        string? indexNameFilter = null,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        return await Database(db)
            .GetIndexesAsync(db, schemaName, tableName, indexNameFilter, tx, cancellationToken)
            .ConfigureAwait(false);
    }

    /// <summary>
    /// Gets the names of indexes on a specified column.
    /// </summary>
    /// <typeparam name="T">The type representing the table.</typeparam>
    /// <param name="db">The database connection.</param>
    /// <param name="columnName">The column name.</param>
    /// <param name="tx">The transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>A list of index names on the column.</returns>
    public static Task<List<string>> GetIndexNamesOnColumnAsync<T>(
        this IDbConnection db,
        string columnName,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    ) => db.GetIndexNamesOnColumnAsync(
            typeof(T),
            columnName,
            tx,
            cancellationToken
        );

    /// <summary>
    /// Gets the names of indexes on a specified column.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="type">The type representing the table.</param>
    /// <param name="columnName">The column name.</param>
    /// <param name="tx">The transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>A list of index names on the column.</returns>
    public static async Task<List<string>> GetIndexNamesOnColumnAsync(
        this IDbConnection db,
        Type type,
        string columnName,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        ArgumentNullException.ThrowIfNull(type);
        var (schemaName, tableName) = DmTableFactory.GetTableName(type);
        return await Database(db)
            .GetIndexNamesOnColumnAsync(db, schemaName, tableName, columnName, tx, cancellationToken)
            .ConfigureAwait(false);
    }

    /// <summary>
    /// Gets the names of indexes on a specified column.
    /// </summary>
    /// <typeparam name="T">The type representing the table.</typeparam>
    /// <param name="db">The database connection.</param>
    /// <param name="columnExpression">An expression representing the column.</param>
    /// <param name="tx">The transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>A list of index names on the column.</returns>
    public static async Task<List<string>> GetIndexNamesOnColumnAsync<T>(
        this IDbConnection db,
        Expression<Func<T, object>> columnExpression,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        var (schemaName, tableName) = DmTableFactory.GetTableName(typeof(T));
        return await Database(db)
            .GetIndexNamesOnColumnAsync(
                db,
                schemaName,
                tableName,
                DmTableFactory.GetColumnName(columnExpression),
                tx,
                cancellationToken
            )
            .ConfigureAwait(false);
    }

    /// <summary>
    /// Gets the names of indexes on a specified column.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="schemaName">The schema name.</param>
    /// <param name="tableName">The table name.</param>
    /// <param name="columnName">The column name.</param>
    /// <param name="tx">The transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>A list of index names on the column.</returns>
    public static async Task<List<string>> GetIndexNamesOnColumnAsync(
        this IDbConnection db,
        string? schemaName,
        string tableName,
        string columnName,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        return await Database(db)
            .GetIndexNamesOnColumnAsync(db, schemaName, tableName, columnName, tx, cancellationToken)
            .ConfigureAwait(false);
    }

    /// <summary>
    /// Gets the names of indexes on a specified table.
    /// </summary>
    /// <typeparam name="T">The type representing the table.</typeparam>
    /// <param name="db">The database connection.</param>
    /// <param name="indexNameFilter">The index name filter.</param>
    /// <param name="tx">The transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>A list of index names on the table.</returns>
    public static Task<List<string>> GetIndexNamesAsync<T>(
        this IDbConnection db,
        string? indexNameFilter = null,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    ) => db.GetIndexNamesAsync(
            typeof(T),
            indexNameFilter,
            tx,
            cancellationToken
        );

    /// <summary>
    /// Gets the names of indexes on a specified table.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="type">The type representing the table.</param>
    /// <param name="indexNameFilter">The index name filter.</param>
    /// <param name="tx">The transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>A list of index names on the table.</returns>
    public static async Task<List<string>> GetIndexNamesAsync(
        this IDbConnection db,
        Type type,
        string? indexNameFilter = null,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        ArgumentNullException.ThrowIfNull(type);
        var (schemaName, tableName) = DmTableFactory.GetTableName(type);
        return await Database(db)
            .GetIndexNamesAsync(db, schemaName, tableName, indexNameFilter, tx, cancellationToken)
            .ConfigureAwait(false);
    }

    /// <summary>
    /// Gets the names of indexes on a specified table.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="schemaName">The schema name.</param>
    /// <param name="tableName">The table name.</param>
    /// <param name="indexNameFilter">The index name filter.</param>
    /// <param name="tx">The transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>A list of index names on the table.</returns>
    // Ahead of the (Type, filter) overload, so that GetIndexNamesAsync(null, "table") stays this one.
    [OverloadResolutionPriority(1)]
    public static async Task<List<string>> GetIndexNamesAsync(
        this IDbConnection db,
        string? schemaName,
        string tableName,
        string? indexNameFilter = null,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        return await Database(db)
            .GetIndexNamesAsync(db, schemaName, tableName, indexNameFilter, tx, cancellationToken)
            .ConfigureAwait(false);
    }

    /// <summary>
    /// Drops indexes on a specified column if they exist.
    /// </summary>
    /// <typeparam name="T">The type representing the table.</typeparam>
    /// <param name="db">The database connection.</param>
    /// <param name="columnName">The column name.</param>
    /// <param name="tx">The transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>True if the indexes were dropped, otherwise false.</returns>
    public static Task<bool> DropIndexesOnColumnIfExistsAsync<T>(
        this IDbConnection db,
        string columnName,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    ) => db.DropIndexesOnColumnIfExistsAsync(
            typeof(T),
            columnName,
            tx,
            cancellationToken
        );

    /// <summary>
    /// Drops indexes on a specified column if they exist.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="type">The type representing the table.</param>
    /// <param name="columnName">The column name.</param>
    /// <param name="tx">The transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>True if the indexes were dropped, otherwise false.</returns>
    public static async Task<bool> DropIndexesOnColumnIfExistsAsync(
        this IDbConnection db,
        Type type,
        string columnName,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        ArgumentNullException.ThrowIfNull(type);
        var (schemaName, tableName) = DmTableFactory.GetTableName(type);
        return await Database(db)
            .DropIndexesOnColumnIfExistsAsync(db, schemaName, tableName, columnName, tx, cancellationToken)
            .ConfigureAwait(false);
    }

    /// <summary>
    /// Drops indexes on a specified column if they exist.
    /// </summary>
    /// <typeparam name="T">The type representing the table.</typeparam>
    /// <param name="db">The database connection.</param>
    /// <param name="columnExpression">An expression representing the column.</param>
    /// <param name="tx">The transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>True if the indexes were dropped, otherwise false.</returns>
    public static async Task<bool> DropIndexesOnColumnIfExistsAsync<T>(
        this IDbConnection db,
        Expression<Func<T, object>> columnExpression,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        var (schemaName, tableName) = DmTableFactory.GetTableName(typeof(T));
        return await Database(db)
            .DropIndexesOnColumnIfExistsAsync(
                db,
                schemaName,
                tableName,
                DmTableFactory.GetColumnName(columnExpression),
                tx,
                cancellationToken
            )
            .ConfigureAwait(false);
    }

    /// <summary>
    /// Drops indexes on a specified column if they exist.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="schemaName">The schema name.</param>
    /// <param name="tableName">The table name.</param>
    /// <param name="columnName">The column name.</param>
    /// <param name="tx">The transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>True if the indexes were dropped, otherwise false.</returns>
    public static async Task<bool> DropIndexesOnColumnIfExistsAsync(
        this IDbConnection db,
        string? schemaName,
        string tableName,
        string columnName,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        return await Database(db)
            .DropIndexesOnColumnIfExistsAsync(db, schemaName, tableName, columnName, tx, cancellationToken)
            .ConfigureAwait(false);
    }

    /// <summary>
    /// Drops a specified index if it exists.
    /// </summary>
    /// <typeparam name="T">The type representing the table.</typeparam>
    /// <param name="db">The database connection.</param>
    /// <param name="indexName">The index name.</param>
    /// <param name="tx">The transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>True if the index was dropped, otherwise false.</returns>
    public static Task<bool> DropIndexIfExistsAsync<T>(
        this IDbConnection db,
        string indexName,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    ) => db.DropIndexIfExistsAsync(
            typeof(T),
            indexName,
            tx,
            cancellationToken
        );

    /// <summary>
    /// Drops a specified index if it exists.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="type">The type representing the table.</param>
    /// <param name="indexName">The index name.</param>
    /// <param name="tx">The transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>True if the index was dropped, otherwise false.</returns>
    public static async Task<bool> DropIndexIfExistsAsync(
        this IDbConnection db,
        Type type,
        string indexName,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        ArgumentNullException.ThrowIfNull(type);
        var (schemaName, tableName) = DmTableFactory.GetTableName(type);
        return await Database(db)
            .DropIndexIfExistsAsync(db, schemaName, tableName, indexName, tx, cancellationToken)
            .ConfigureAwait(false);
    }

    /// <summary>
    /// Drops a specified index if it exists.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="schemaName">The schema name.</param>
    /// <param name="tableName">The table name.</param>
    /// <param name="indexName">The index name.</param>
    /// <param name="tx">The transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>True if the index was dropped, otherwise false.</returns>
    public static async Task<bool> DropIndexIfExistsAsync(
        this IDbConnection db,
        string? schemaName,
        string tableName,
        string indexName,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        return await Database(db)
            .DropIndexIfExistsAsync(db, schemaName, tableName, indexName, tx, cancellationToken)
            .ConfigureAwait(false);
    }

    /// <summary>
    /// Renames an index if it exists.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="schemaName">The schema name.</param>
    /// <param name="tableName">The table name.</param>
    /// <param name="indexName">The current name.</param>
    /// <param name="newIndexName">The new name.</param>
    /// <param name="tx">The transaction to use, or null.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>True if it was renamed; false if it does not exist, or the new name is already taken.</returns>
    public static async Task<bool> RenameIndexIfExistsAsync(
        this IDbConnection db,
        string? schemaName,
        string tableName,
        string indexName,
        string newIndexName,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        return await Database(db)
            .RenameIndexIfExistsAsync(db, schemaName, tableName, indexName, newIndexName, tx, cancellationToken)
            .ConfigureAwait(false);
    }

    /// <summary>
    /// Renames an index if it exists.
    /// </summary>
    /// <typeparam name="T">The type representing the table.</typeparam>
    /// <param name="db">The database connection.</param>
    /// <param name="indexName">The current name.</param>
    /// <param name="newIndexName">The new name.</param>
    /// <param name="tx">The transaction to use, or null.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>True if it was renamed; false if it does not exist, or the new name is already taken.</returns>
    public static Task<bool> RenameIndexIfExistsAsync<T>(
        this IDbConnection db,
        string indexName,
        string newIndexName,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    ) => db.RenameIndexIfExistsAsync(
            typeof(T),
            indexName,
            newIndexName,
            tx,
            cancellationToken
        );

    /// <summary>
    /// Renames an index if it exists.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="type">The type representing the table.</param>
    /// <param name="indexName">The current name.</param>
    /// <param name="newIndexName">The new name.</param>
    /// <param name="tx">The transaction to use, or null.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>True if it was renamed; false if it does not exist, or the new name is already taken.</returns>
    public static async Task<bool> RenameIndexIfExistsAsync(
        this IDbConnection db,
        Type type,
        string indexName,
        string newIndexName,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        ArgumentNullException.ThrowIfNull(type);
        var (schemaName, tableName) = DmTableFactory.GetTableName(type);
        return await Database(db)
            .RenameIndexIfExistsAsync(db, schemaName, tableName, indexName, newIndexName, tx, cancellationToken)
            .ConfigureAwait(false);
    }

    #endregion // IDatabaseIndexMethods
}

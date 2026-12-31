using System.Data;
using MJCZone.DapperMatic.Models;

namespace MJCZone.DapperMatic.Interfaces;

/// <summary>
/// Provides database index methods for database operations.
/// </summary>
public interface IDatabaseIndexMethods
{
    /// <summary>
    /// Creates an index if it does not already exist.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="index">The index.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>A task that represents the asynchronous operation. The task result contains a boolean indicating success.</returns>
    Task<bool> CreateIndexIfNotExistsAsync(
        IDbConnection db,
        DmIndex index,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    );

    /// <summary>
    /// Creates an index if it does not already exist.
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
    /// <param name="isUnique">Indicates whether the index is unique.</param>
    /// <param name="includedColumns">
    /// The columns to store besides the keys. PostgreSQL and SQL Server support this. On MySQL, MariaDB and SQLite,
    /// DapperMatic creates the index without them. It finds the same rows.
    /// </param>
    /// <param name="condition">
    /// The condition that a row must meet to be in the index, such as <c>deleted_at IS NULL</c>. PostgreSQL, SQL Server and
    /// SQLite support this. On MySQL and MariaDB, DapperMatic creates an index that is not unique without the condition,
    /// and does not create a unique index, because it would refuse valid rows.
    /// </param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>A task that represents the asynchronous operation. The task result contains a boolean indicating success.</returns>
    Task<bool> CreateIndexIfNotExistsAsync(
        IDbConnection db,
        string? schemaName,
        string tableName,
        string indexName,
        DmOrderedColumn[] columns,
        bool isUnique = false,
        string[]? includedColumns = null,
        string? condition = null,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    );

    /// <summary>
    /// Replaces an index with another one of the same name, if it exists. If the database refuses the new index, the old one
    /// stays.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="index">The new definition of the index.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>
    /// True if the index was replaced. False if it does not exist, or if the database does not support the new index.
    /// </returns>
    Task<bool> AlterIndexIfExistsAsync(
        IDbConnection db,
        DmIndex index,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    );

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
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>
    /// True if the index was replaced. False if it does not exist, or if the database does not support the new index.
    /// </returns>
    Task<bool> AlterIndexIfExistsAsync(
        IDbConnection db,
        string? schemaName,
        string tableName,
        string indexName,
        DmOrderedColumn[] columns,
        bool isUnique = false,
        string[]? includedColumns = null,
        string? condition = null,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    );

    /// <summary>
    /// Gets the index that DapperMatic creates on this database for a declared index.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="index">The declared index.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>
    /// The index, which is null when the database cannot have it, and a note that says what the database does not support,
    /// which is null when it supports everything.
    /// </returns>
    Task<(DmIndex? Index, string? Note)> GetSupportedIndexAsync(
        IDbConnection db,
        DmIndex index,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    );

    /// <summary>
    /// Determines whether a stored index is the same as a declared one.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="declared">The declared index, as <see cref="GetSupportedIndexAsync"/> returns it.</param>
    /// <param name="stored">The stored index, with the name that its table has in the database.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>
    /// <c>true</c> if they are the same, <c>false</c> if they differ, or null if the database does not let DapperMatic compare
    /// their expressions.
    /// </returns>
    Task<bool?> IsSameIndexAsync(
        IDbConnection db,
        DmIndex declared,
        DmIndex stored,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    );

    /// <summary>
    /// Checks if an index exists on a specific column.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="schemaName">The schema name.</param>
    /// <param name="tableName">The table name.</param>
    /// <param name="columnName">The column name.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>A task that represents the asynchronous operation. The task result contains a boolean indicating existence.</returns>
    Task<bool> DoesIndexExistOnColumnAsync(
        IDbConnection db,
        string? schemaName,
        string tableName,
        string columnName,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    );

    /// <summary>
    /// Checks if an index exists.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="schemaName">The schema name.</param>
    /// <param name="tableName">The table name.</param>
    /// <param name="indexName">The index name.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>A task that represents the asynchronous operation. The task result contains a boolean indicating existence.</returns>
    Task<bool> DoesIndexExistAsync(
        IDbConnection db,
        string? schemaName,
        string tableName,
        string indexName,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    );

    /// <summary>
    /// Gets the indexes on a specific column.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="schemaName">The schema name.</param>
    /// <param name="tableName">The table name.</param>
    /// <param name="columnName">The column name.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>A task that represents the asynchronous operation. The task result contains a list of indexes.</returns>
    Task<List<DmIndex>> GetIndexesOnColumnAsync(
        IDbConnection db,
        string? schemaName,
        string tableName,
        string columnName,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    );

    /// <summary>
    /// Gets a specific index.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="schemaName">The schema name.</param>
    /// <param name="tableName">The table name.</param>
    /// <param name="indexName">The index name.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>A task that represents the asynchronous operation. The task result contains the index.</returns>
    Task<DmIndex?> GetIndexAsync(
        IDbConnection db,
        string? schemaName,
        string tableName,
        string indexName,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    );

    /// <summary>
    /// Gets the indexes.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="schemaName">The schema name.</param>
    /// <param name="tableName">The table name.</param>
    /// <param name="indexNameFilter">The index name filter.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>A task that represents the asynchronous operation. The task result contains a list of indexes.</returns>
    Task<List<DmIndex>> GetIndexesAsync(
        IDbConnection db,
        string? schemaName,
        string tableName,
        string? indexNameFilter = null,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    );

    /// <summary>
    /// Gets the index names on a specific column.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="schemaName">The schema name.</param>
    /// <param name="tableName">The table name.</param>
    /// <param name="columnName">The column name.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>A task that represents the asynchronous operation. The task result contains a list of index names.</returns>
    Task<List<string>> GetIndexNamesOnColumnAsync(
        IDbConnection db,
        string? schemaName,
        string tableName,
        string columnName,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    );

    /// <summary>
    /// Gets the index names.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="schemaName">The schema name.</param>
    /// <param name="tableName">The table name.</param>
    /// <param name="indexNameFilter">The index name filter.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>A task that represents the asynchronous operation. The task result contains a list of index names.</returns>
    Task<List<string>> GetIndexNamesAsync(
        IDbConnection db,
        string? schemaName,
        string tableName,
        string? indexNameFilter = null,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    );

    /// <summary>
    /// Drops the indexes on a specific column if they exist.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="schemaName">The schema name.</param>
    /// <param name="tableName">The table name.</param>
    /// <param name="columnName">The column name.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>A task that represents the asynchronous operation. The task result contains a boolean indicating success.</returns>
    Task<bool> DropIndexesOnColumnIfExistsAsync(
        IDbConnection db,
        string? schemaName,
        string tableName,
        string columnName,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    );

    /// <summary>
    /// Drops an index if it exists.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="schemaName">The schema name.</param>
    /// <param name="tableName">The table name.</param>
    /// <param name="indexName">The index name.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>A task that represents the asynchronous operation. The task result contains a boolean indicating success.</returns>
    Task<bool> DropIndexIfExistsAsync(
        IDbConnection db,
        string? schemaName,
        string tableName,
        string indexName,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    );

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
    Task<bool> RenameIndexIfExistsAsync(
        IDbConnection db,
        string? schemaName,
        string tableName,
        string indexName,
        string newIndexName,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    );
}

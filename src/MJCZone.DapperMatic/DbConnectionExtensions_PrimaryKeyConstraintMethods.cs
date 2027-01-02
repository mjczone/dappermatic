using System.Data;
using MJCZone.DapperMatic.Models;

namespace MJCZone.DapperMatic;

public static partial class DbConnectionExtensions
{
    #region IDatabasePrimaryKeyConstraintMethods

    /// <summary>
    /// Checks if a primary key constraint exists in the specified table.
    /// </summary>
    /// <typeparam name="T">The type representing the table.</typeparam>
    /// <param name="db">The database connection.</param>
    /// <param name="tx">The transaction to use, or null.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>True if the primary key constraint exists, otherwise false.</returns>
    public static Task<bool> DoesPrimaryKeyConstraintExistAsync<T>(
        this IDbConnection db,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    ) => db.DoesPrimaryKeyConstraintExistAsync(
            typeof(T),
            tx,
            cancellationToken
        );

    /// <summary>
    /// Checks if a primary key constraint exists in the specified table.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="type">The type representing the table.</param>
    /// <param name="tx">The transaction to use, or null.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>True if the primary key constraint exists, otherwise false.</returns>
    public static async Task<bool> DoesPrimaryKeyConstraintExistAsync(
        this IDbConnection db,
        Type type,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        ArgumentNullException.ThrowIfNull(type);
        var (schemaName, tableName) = DmTableFactory.GetTableName(type);
        return await Database(db)
            .DoesPrimaryKeyConstraintExistAsync(db, schemaName, tableName, tx, cancellationToken)
            .ConfigureAwait(false);
    }

    /// <summary>
    /// Checks if a primary key constraint exists in the specified table.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="schemaName">The schema name.</param>
    /// <param name="tableName">The table name.</param>
    /// <param name="tx">The transaction to use, or null.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>True if the primary key constraint exists, otherwise false.</returns>
    public static async Task<bool> DoesPrimaryKeyConstraintExistAsync(
        this IDbConnection db,
        string? schemaName,
        string tableName,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        return await Database(db)
            .DoesPrimaryKeyConstraintExistAsync(db, schemaName, tableName, tx, cancellationToken)
            .ConfigureAwait(false);
    }

    /// <summary>
    /// Creates a primary key constraint if it does not exist.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="constraint">The primary key constraint.</param>
    /// <param name="tx">The transaction to use, or null.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>True if the primary key constraint was created, otherwise false.</returns>
    public static async Task<bool> CreatePrimaryKeyConstraintIfNotExistsAsync(
        this IDbConnection db,
        DmPrimaryKeyConstraint constraint,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        return await Database(db)
            .CreatePrimaryKeyConstraintIfNotExistsAsync(db, constraint, tx, cancellationToken)
            .ConfigureAwait(false);
    }

    /// <summary>
    /// Creates a primary key constraint if it does not exist.
    /// </summary>
    /// <typeparam name="T">The type representing the table.</typeparam>
    /// <param name="db">The database connection.</param>
    /// <param name="constraintName">The constraint name.</param>
    /// <param name="columns">The columns that make up the primary key.</param>
    /// <param name="tx">The transaction to use, or null.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>True if the primary key constraint was created, otherwise false.</returns>
    public static Task<bool> CreatePrimaryKeyConstraintIfNotExistsAsync<T>(
        this IDbConnection db,
        string constraintName,
        DmOrderedColumn[] columns,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    ) => db.CreatePrimaryKeyConstraintIfNotExistsAsync(
            typeof(T),
            constraintName,
            columns,
            tx,
            cancellationToken
        );

    /// <summary>
    /// Creates a primary key constraint if it does not exist.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="type">The type representing the table.</param>
    /// <param name="constraintName">The constraint name.</param>
    /// <param name="columns">The columns that make up the primary key.</param>
    /// <param name="tx">The transaction to use, or null.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>True if the primary key constraint was created, otherwise false.</returns>
    public static async Task<bool> CreatePrimaryKeyConstraintIfNotExistsAsync(
        this IDbConnection db,
        Type type,
        string constraintName,
        DmOrderedColumn[] columns,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        ArgumentNullException.ThrowIfNull(type);
        var (schemaName, tableName) = DmTableFactory.GetTableName(type);
        return await Database(db)
            .CreatePrimaryKeyConstraintIfNotExistsAsync(
                db,
                schemaName,
                tableName,
                constraintName,
                columns,
                tx,
                cancellationToken
            )
            .ConfigureAwait(false);
    }

    /// <summary>
    /// Creates a primary key constraint if it does not exist.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="schemaName">The schema name.</param>
    /// <param name="tableName">The table name.</param>
    /// <param name="constraintName">The constraint name.</param>
    /// <param name="columns">The columns that make up the primary key.</param>
    /// <param name="tx">The transaction to use, or null.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>True if the primary key constraint was created, otherwise false.</returns>
    public static async Task<bool> CreatePrimaryKeyConstraintIfNotExistsAsync(
        this IDbConnection db,
        string? schemaName,
        string tableName,
        string constraintName,
        DmOrderedColumn[] columns,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        return await Database(db)
            .CreatePrimaryKeyConstraintIfNotExistsAsync(
                db,
                schemaName,
                tableName,
                constraintName,
                columns,
                tx,
                cancellationToken
            )
            .ConfigureAwait(false);
    }

    /// <summary>
    /// Gets the primary key constraint for the specified table.
    /// </summary>
    /// <typeparam name="T">The type representing the table.</typeparam>
    /// <param name="db">The database connection.</param>
    /// <param name="tx">The transaction to use, or null.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The primary key constraint, or null if it does not exist.</returns>
    public static Task<DmPrimaryKeyConstraint?> GetPrimaryKeyConstraintAsync<T>(
        this IDbConnection db,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    ) => db.GetPrimaryKeyConstraintAsync(
            typeof(T),
            tx,
            cancellationToken
        );

    /// <summary>
    /// Gets the primary key constraint for the specified table.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="type">The type representing the table.</param>
    /// <param name="tx">The transaction to use, or null.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The primary key constraint, or null if it does not exist.</returns>
    public static async Task<DmPrimaryKeyConstraint?> GetPrimaryKeyConstraintAsync(
        this IDbConnection db,
        Type type,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        ArgumentNullException.ThrowIfNull(type);
        var (schemaName, tableName) = DmTableFactory.GetTableName(type);
        return await Database(db)
            .GetPrimaryKeyConstraintAsync(db, schemaName, tableName, tx, cancellationToken)
            .ConfigureAwait(false);
    }

    /// <summary>
    /// Gets the primary key constraint for the specified table.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="schemaName">The schema name.</param>
    /// <param name="tableName">The table name.</param>
    /// <param name="tx">The transaction to use, or null.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The primary key constraint, or null if it does not exist.</returns>
    public static async Task<DmPrimaryKeyConstraint?> GetPrimaryKeyConstraintAsync(
        this IDbConnection db,
        string? schemaName,
        string tableName,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        return await Database(db)
            .GetPrimaryKeyConstraintAsync(db, schemaName, tableName, tx, cancellationToken)
            .ConfigureAwait(false);
    }

    /// <summary>
    /// Drops the primary key constraint if it exists.
    /// </summary>
    /// <typeparam name="T">The type representing the table.</typeparam>
    /// <param name="db">The database connection.</param>
    /// <param name="tx">The transaction to use, or null.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>True if the primary key constraint was dropped, otherwise false.</returns>
    public static Task<bool> DropPrimaryKeyConstraintIfExistsAsync<T>(
        this IDbConnection db,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    ) => db.DropPrimaryKeyConstraintIfExistsAsync(
            typeof(T),
            tx,
            cancellationToken
        );

    /// <summary>
    /// Drops the primary key constraint if it exists.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="type">The type representing the table.</param>
    /// <param name="tx">The transaction to use, or null.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>True if the primary key constraint was dropped, otherwise false.</returns>
    public static async Task<bool> DropPrimaryKeyConstraintIfExistsAsync(
        this IDbConnection db,
        Type type,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        ArgumentNullException.ThrowIfNull(type);
        var (schemaName, tableName) = DmTableFactory.GetTableName(type);
        return await Database(db)
            .DropPrimaryKeyConstraintIfExistsAsync(db, schemaName, tableName, tx, cancellationToken)
            .ConfigureAwait(false);
    }

    /// <summary>
    /// Drops the primary key constraint if it exists.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="schemaName">The schema name.</param>
    /// <param name="tableName">The table name.</param>
    /// <param name="tx">The transaction to use, or null.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>True if the primary key constraint was dropped, otherwise false.</returns>
    public static async Task<bool> DropPrimaryKeyConstraintIfExistsAsync(
        this IDbConnection db,
        string? schemaName,
        string tableName,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        return await Database(db)
            .DropPrimaryKeyConstraintIfExistsAsync(db, schemaName, tableName, tx, cancellationToken)
            .ConfigureAwait(false);
    }

    /// <summary>
    /// Renames the primary key constraint of a table if it has one.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="schemaName">The schema name.</param>
    /// <param name="tableName">The table name.</param>
    /// <param name="newConstraintName">The new name.</param>
    /// <param name="tx">The transaction to use, or null.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>
    /// True if it was renamed; false if the table has no primary key, or the key already has the new name. Always false on MySQL and
    /// MariaDB, where every primary key is called <c>PRIMARY</c>.
    /// </returns>
    /// <exception cref="ArgumentException">The new name is empty or has an unsupported character, also on MySQL and MariaDB.</exception>
    public static async Task<bool> RenamePrimaryKeyConstraintIfExistsAsync(
        this IDbConnection db,
        string? schemaName,
        string tableName,
        string newConstraintName,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        return await Database(db)
            .RenamePrimaryKeyConstraintIfExistsAsync(db, schemaName, tableName, newConstraintName, tx, cancellationToken)
            .ConfigureAwait(false);
    }

    /// <summary>
    /// Renames the primary key constraint of a table if it has one.
    /// </summary>
    /// <typeparam name="T">The type representing the table.</typeparam>
    /// <param name="db">The database connection.</param>
    /// <param name="newConstraintName">The new name.</param>
    /// <param name="tx">The transaction to use, or null.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>
    /// True if it was renamed; false if the table has no primary key, or the key already has the new name. Always false on MySQL and
    /// MariaDB, where every primary key is called <c>PRIMARY</c>.
    /// </returns>
    /// <exception cref="ArgumentException">The new name is empty or has an unsupported character, also on MySQL and MariaDB.</exception>
    public static Task<bool> RenamePrimaryKeyConstraintIfExistsAsync<T>(
        this IDbConnection db,
        string newConstraintName,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    ) => db.RenamePrimaryKeyConstraintIfExistsAsync(
            typeof(T),
            newConstraintName,
            tx,
            cancellationToken
        );

    /// <summary>
    /// Renames the primary key constraint of a table if it has one.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="type">The type representing the table.</param>
    /// <param name="newConstraintName">The new name.</param>
    /// <param name="tx">The transaction to use, or null.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>
    /// True if it was renamed; false if the table has no primary key, or the key already has the new name. Always false on MySQL and
    /// MariaDB, where every primary key is called <c>PRIMARY</c>.
    /// </returns>
    /// <exception cref="ArgumentException">The new name is empty or has an unsupported character, also on MySQL and MariaDB.</exception>
    public static async Task<bool> RenamePrimaryKeyConstraintIfExistsAsync(
        this IDbConnection db,
        Type type,
        string newConstraintName,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        ArgumentNullException.ThrowIfNull(type);
        var (schemaName, tableName) = DmTableFactory.GetTableName(type);
        return await Database(db)
            .RenamePrimaryKeyConstraintIfExistsAsync(db, schemaName, tableName, newConstraintName, tx, cancellationToken)
            .ConfigureAwait(false);
    }

    /// <summary>
    /// Determines whether the database keeps the name of a primary key. If not, a name that you give it is ignored, and it cannot be renamed.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <returns>True if it does; otherwise, false.</returns>
    public static bool SupportsPrimaryKeyNames(this IDbConnection db)
    {
        return Database(db).SupportsPrimaryKeyNames;
    }

    #endregion // IDatabasePrimaryKeyConstraintMethods
}

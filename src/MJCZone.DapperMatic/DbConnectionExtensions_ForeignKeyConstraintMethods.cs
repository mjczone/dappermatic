using System.Data;
using System.Linq.Expressions;
using System.Runtime.CompilerServices;
using MJCZone.DapperMatic.Models;

namespace MJCZone.DapperMatic;

public static partial class DbConnectionExtensions
{
    #region IDatabaseForeignKeyConstraintMethods

    /// <summary>
    /// Checks if a foreign key constraint exists on a specific column.
    /// </summary>
    /// <typeparam name="T">The type representing the table.</typeparam>
    /// <param name="db">The database connection.</param>
    /// <param name="columnName">The column name.</param>
    /// <param name="tx">The transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>True if the foreign key constraint exists, otherwise false.</returns>
    public static Task<bool> DoesForeignKeyConstraintExistOnColumnAsync<T>(
        this IDbConnection db,
        string columnName,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    ) => db.DoesForeignKeyConstraintExistOnColumnAsync(
            typeof(T),
            columnName,
            tx,
            cancellationToken
        );

    /// <summary>
    /// Checks if a foreign key constraint exists on a specific column.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="type">The type representing the table.</param>
    /// <param name="columnName">The column name.</param>
    /// <param name="tx">The transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>True if the foreign key constraint exists, otherwise false.</returns>
    public static async Task<bool> DoesForeignKeyConstraintExistOnColumnAsync(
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
            .DoesForeignKeyConstraintExistOnColumnAsync(db, schemaName, tableName, columnName, tx, cancellationToken)
            .ConfigureAwait(false);
    }

    /// <summary>
    /// Checks if a foreign key constraint exists on a specific column.
    /// </summary>
    /// <typeparam name="T">The type representing the table.</typeparam>
    /// <param name="db">The database connection.</param>
    /// <param name="columnExpression">An expression representing the column.</param>
    /// <param name="tx">The transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>True if the foreign key constraint exists, otherwise false.</returns>
    public static async Task<bool> DoesForeignKeyConstraintExistOnColumnAsync<T>(
        this IDbConnection db,
        Expression<Func<T, object>> columnExpression,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        var (schemaName, tableName) = DmTableFactory.GetTableName(typeof(T));
        return await Database(db)
            .DoesForeignKeyConstraintExistOnColumnAsync(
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
    /// Checks if a foreign key constraint exists on a specific column.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="schemaName">The schema name.</param>
    /// <param name="tableName">The table name.</param>
    /// <param name="columnName">The column name.</param>
    /// <param name="tx">The transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>True if the foreign key constraint exists, otherwise false.</returns>
    public static async Task<bool> DoesForeignKeyConstraintExistOnColumnAsync(
        this IDbConnection db,
        string? schemaName,
        string tableName,
        string columnName,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        return await Database(db)
            .DoesForeignKeyConstraintExistOnColumnAsync(db, schemaName, tableName, columnName, tx, cancellationToken)
            .ConfigureAwait(false);
    }

    /// <summary>
    /// Checks if a foreign key constraint exists.
    /// </summary>
    /// <typeparam name="T">The type representing the table.</typeparam>
    /// <param name="db">The database connection.</param>
    /// <param name="constraintName">The constraint name.</param>
    /// <param name="tx">The transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>True if the foreign key constraint exists, otherwise false.</returns>
    public static Task<bool> DoesForeignKeyConstraintExistAsync<T>(
        this IDbConnection db,
        string constraintName,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    ) => db.DoesForeignKeyConstraintExistAsync(
            typeof(T),
            constraintName,
            tx,
            cancellationToken
        );

    /// <summary>
    /// Checks if a foreign key constraint exists.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="type">The type representing the table.</param>
    /// <param name="constraintName">The constraint name.</param>
    /// <param name="tx">The transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>True if the foreign key constraint exists, otherwise false.</returns>
    public static async Task<bool> DoesForeignKeyConstraintExistAsync(
        this IDbConnection db,
        Type type,
        string constraintName,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        ArgumentNullException.ThrowIfNull(type);
        var (schemaName, tableName) = DmTableFactory.GetTableName(type);
        return await Database(db)
            .DoesForeignKeyConstraintExistAsync(db, schemaName, tableName, constraintName, tx, cancellationToken)
            .ConfigureAwait(false);
    }

    /// <summary>
    /// Checks if a foreign key constraint exists.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="schemaName">The schema name.</param>
    /// <param name="tableName">The table name.</param>
    /// <param name="constraintName">The constraint name.</param>
    /// <param name="tx">The transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>True if the foreign key constraint exists, otherwise false.</returns>
    public static async Task<bool> DoesForeignKeyConstraintExistAsync(
        this IDbConnection db,
        string? schemaName,
        string tableName,
        string constraintName,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        return await Database(db)
            .DoesForeignKeyConstraintExistAsync(db, schemaName, tableName, constraintName, tx, cancellationToken)
            .ConfigureAwait(false);
    }

    /// <summary>
    /// Creates a foreign key constraint if it does not exist.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="constraint">The foreign key constraint.</param>
    /// <param name="tx">The transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>True if the foreign key constraint was created, otherwise false.</returns>
    public static async Task<bool> CreateForeignKeyConstraintIfNotExistsAsync(
        this IDbConnection db,
        DmForeignKeyConstraint constraint,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        return await Database(db)
            .CreateForeignKeyConstraintIfNotExistsAsync(db, constraint, tx, cancellationToken)
            .ConfigureAwait(false);
    }

    /// <summary>
    /// Creates a foreign key constraint if it does not exist.
    /// </summary>
    /// <typeparam name="T">The type representing the table.</typeparam>
    /// <param name="db">The database connection.</param>
    /// <param name="constraintName">The constraint name.</param>
    /// <param name="sourceColumns">The source columns.</param>
    /// <param name="referencedTableName">The referenced table name.</param>
    /// <param name="referencedColumns">The referenced columns.</param>
    /// <param name="onDelete">The action on delete.</param>
    /// <param name="onUpdate">The action on update.</param>
    /// <param name="referencedSchemaName">The schema of the referenced table. Null, the default, is the table's own schema, and an empty string the database's default one. Ignored by databases without schemas.</param>
    /// <param name="tx">The transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>True if the foreign key constraint was created, otherwise false.</returns>
    public static Task<bool> CreateForeignKeyConstraintIfNotExistsAsync<T>(
        this IDbConnection db,
        string constraintName,
        DmOrderedColumn[] sourceColumns,
        string referencedTableName,
        DmOrderedColumn[] referencedColumns,
        DmForeignKeyAction onDelete = DmForeignKeyAction.NoAction,
        DmForeignKeyAction onUpdate = DmForeignKeyAction.NoAction,
        string? referencedSchemaName = null,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    ) => db.CreateForeignKeyConstraintIfNotExistsAsync(
            typeof(T),
            constraintName,
            sourceColumns,
            referencedTableName,
            referencedColumns,
            onDelete,
            onUpdate,
            referencedSchemaName,
            tx,
            cancellationToken
        );

    /// <summary>
    /// Creates a foreign key constraint if it does not exist.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="type">The type representing the table.</param>
    /// <param name="constraintName">The constraint name.</param>
    /// <param name="sourceColumns">The source columns.</param>
    /// <param name="referencedTableName">The referenced table name.</param>
    /// <param name="referencedColumns">The referenced columns.</param>
    /// <param name="onDelete">The action on delete.</param>
    /// <param name="onUpdate">The action on update.</param>
    /// <param name="referencedSchemaName">The schema of the referenced table. Null, the default, is the table's own schema, and an empty string the database's default one. Ignored by databases without schemas.</param>
    /// <param name="tx">The transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>True if the foreign key constraint was created, otherwise false.</returns>
    public static async Task<bool> CreateForeignKeyConstraintIfNotExistsAsync(
        this IDbConnection db,
        Type type,
        string constraintName,
        DmOrderedColumn[] sourceColumns,
        string referencedTableName,
        DmOrderedColumn[] referencedColumns,
        DmForeignKeyAction onDelete = DmForeignKeyAction.NoAction,
        DmForeignKeyAction onUpdate = DmForeignKeyAction.NoAction,
        string? referencedSchemaName = null,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        ArgumentNullException.ThrowIfNull(type);
        var (schemaName, tableName) = DmTableFactory.GetTableName(type);
        return await Database(db)
            .CreateForeignKeyConstraintIfNotExistsAsync(
                db,
                schemaName,
                tableName,
                constraintName,
                sourceColumns,
                referencedTableName,
                referencedColumns,
                onDelete,
                onUpdate,
                referencedSchemaName,
                tx,
                cancellationToken
            )
            .ConfigureAwait(false);
    }

    /// <summary>
    /// Creates a foreign key constraint if it does not exist.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="schemaName">The schema name.</param>
    /// <param name="tableName">The table name.</param>
    /// <param name="constraintName">The constraint name.</param>
    /// <param name="sourceColumns">The source columns.</param>
    /// <param name="referencedTableName">The referenced table name.</param>
    /// <param name="referencedColumns">The referenced columns.</param>
    /// <param name="onDelete">The action on delete.</param>
    /// <param name="onUpdate">The action on update.</param>
    /// <param name="referencedSchemaName">The schema of the referenced table. Null, the default, is the table's own schema, and an empty string the database's default one. Ignored by databases without schemas.</param>
    /// <param name="tx">The transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>True if the foreign key constraint was created, otherwise false.</returns>
    public static async Task<bool> CreateForeignKeyConstraintIfNotExistsAsync(
        this IDbConnection db,
        string? schemaName,
        string tableName,
        string constraintName,
        DmOrderedColumn[] sourceColumns,
        string referencedTableName,
        DmOrderedColumn[] referencedColumns,
        DmForeignKeyAction onDelete = DmForeignKeyAction.NoAction,
        DmForeignKeyAction onUpdate = DmForeignKeyAction.NoAction,
        string? referencedSchemaName = null,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        return await Database(db)
            .CreateForeignKeyConstraintIfNotExistsAsync(
                db,
                schemaName,
                tableName,
                constraintName,
                sourceColumns,
                referencedTableName,
                referencedColumns,
                onDelete,
                onUpdate,
                referencedSchemaName,
                tx,
                cancellationToken
            )
            .ConfigureAwait(false);
    }

    /// <summary>
    /// Gets the foreign key constraint on a specific column.
    /// </summary>
    /// <typeparam name="T">The type representing the table.</typeparam>
    /// <param name="db">The database connection.</param>
    /// <param name="columnName">The column name.</param>
    /// <param name="tx">The transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The foreign key constraint if it exists, otherwise null.</returns>
    public static Task<DmForeignKeyConstraint?> GetForeignKeyConstraintOnColumnAsync<T>(
        this IDbConnection db,
        string columnName,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    ) => db.GetForeignKeyConstraintOnColumnAsync(
            typeof(T),
            columnName,
            tx,
            cancellationToken
        );

    /// <summary>
    /// Gets the foreign key constraint on a specific column.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="type">The type representing the table.</param>
    /// <param name="columnName">The column name.</param>
    /// <param name="tx">The transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The foreign key constraint if it exists, otherwise null.</returns>
    public static async Task<DmForeignKeyConstraint?> GetForeignKeyConstraintOnColumnAsync(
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
            .GetForeignKeyConstraintOnColumnAsync(db, schemaName, tableName, columnName, tx, cancellationToken)
            .ConfigureAwait(false);
    }

    /// <summary>
    /// Gets the foreign key constraint on a specific column.
    /// </summary>
    /// <typeparam name="T">The type representing the table.</typeparam>
    /// <param name="db">The database connection.</param>
    /// <param name="columnExpression">An expression representing the column.</param>
    /// <param name="tx">The transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The foreign key constraint if it exists, otherwise null.</returns>
    public static async Task<DmForeignKeyConstraint?> GetForeignKeyConstraintOnColumnAsync<T>(
        this IDbConnection db,
        Expression<Func<T, object>> columnExpression,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        var (schemaName, tableName) = DmTableFactory.GetTableName(typeof(T));
        return await Database(db)
            .GetForeignKeyConstraintOnColumnAsync(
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
    /// Gets the foreign key constraint on a specific column.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="schemaName">The schema name.</param>
    /// <param name="tableName">The table name.</param>
    /// <param name="columnName">The column name.</param>
    /// <param name="tx">The transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The foreign key constraint if it exists, otherwise null.</returns>
    public static async Task<DmForeignKeyConstraint?> GetForeignKeyConstraintOnColumnAsync(
        this IDbConnection db,
        string? schemaName,
        string tableName,
        string columnName,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        return await Database(db)
            .GetForeignKeyConstraintOnColumnAsync(db, schemaName, tableName, columnName, tx, cancellationToken)
            .ConfigureAwait(false);
    }

    /// <summary>
    /// Gets the foreign key constraint.
    /// </summary>
    /// <typeparam name="T">The type representing the table.</typeparam>
    /// <param name="db">The database connection.</param>
    /// <param name="constraintName">The constraint name.</param>
    /// <param name="tx">The transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The foreign key constraint if it exists, otherwise null.</returns>
    public static Task<DmForeignKeyConstraint?> GetForeignKeyConstraintAsync<T>(
        this IDbConnection db,
        string constraintName,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    ) => db.GetForeignKeyConstraintAsync(
            typeof(T),
            constraintName,
            tx,
            cancellationToken
        );

    /// <summary>
    /// Gets the foreign key constraint.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="type">The type representing the table.</param>
    /// <param name="constraintName">The constraint name.</param>
    /// <param name="tx">The transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The foreign key constraint if it exists, otherwise null.</returns>
    public static async Task<DmForeignKeyConstraint?> GetForeignKeyConstraintAsync(
        this IDbConnection db,
        Type type,
        string constraintName,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        ArgumentNullException.ThrowIfNull(type);
        var (schemaName, tableName) = DmTableFactory.GetTableName(type);
        return await Database(db)
            .GetForeignKeyConstraintAsync(db, schemaName, tableName, constraintName, tx, cancellationToken)
            .ConfigureAwait(false);
    }

    /// <summary>
    /// Gets the foreign key constraint.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="schemaName">The schema name.</param>
    /// <param name="tableName">The table name.</param>
    /// <param name="constraintName">The constraint name.</param>
    /// <param name="tx">The transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The foreign key constraint if it exists, otherwise null.</returns>
    public static async Task<DmForeignKeyConstraint?> GetForeignKeyConstraintAsync(
        this IDbConnection db,
        string? schemaName,
        string tableName,
        string constraintName,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        return await Database(db)
            .GetForeignKeyConstraintAsync(db, schemaName, tableName, constraintName, tx, cancellationToken)
            .ConfigureAwait(false);
    }

    /// <summary>
    /// Gets the foreign key constraints.
    /// </summary>
    /// <typeparam name="T">The type representing the table.</typeparam>
    /// <param name="db">The database connection.</param>
    /// <param name="constraintNameFilter">The constraint name filter.</param>
    /// <param name="tx">The transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>A list of foreign key constraints.</returns>
    public static Task<List<DmForeignKeyConstraint>> GetForeignKeyConstraintsAsync<T>(
        this IDbConnection db,
        string? constraintNameFilter = null,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    ) => db.GetForeignKeyConstraintsAsync(
            typeof(T),
            constraintNameFilter,
            tx,
            cancellationToken
        );

    /// <summary>
    /// Gets the foreign key constraints.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="type">The type representing the table.</param>
    /// <param name="constraintNameFilter">The constraint name filter.</param>
    /// <param name="tx">The transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>A list of foreign key constraints.</returns>
    public static async Task<List<DmForeignKeyConstraint>> GetForeignKeyConstraintsAsync(
        this IDbConnection db,
        Type type,
        string? constraintNameFilter = null,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        ArgumentNullException.ThrowIfNull(type);
        var (schemaName, tableName) = DmTableFactory.GetTableName(type);
        return await Database(db)
            .GetForeignKeyConstraintsAsync(db, schemaName, tableName, constraintNameFilter, tx, cancellationToken)
            .ConfigureAwait(false);
    }

    /// <summary>
    /// Gets the foreign key constraints.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="schemaName">The schema name.</param>
    /// <param name="tableName">The table name.</param>
    /// <param name="constraintNameFilter">The constraint name filter.</param>
    /// <param name="tx">The transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>A list of foreign key constraints.</returns>
    // Ahead of the (Type, filter) overload, so that GetForeignKeyConstraintsAsync(null, "table") stays this one.
    [OverloadResolutionPriority(1)]
    public static async Task<List<DmForeignKeyConstraint>> GetForeignKeyConstraintsAsync(
        this IDbConnection db,
        string? schemaName,
        string tableName,
        string? constraintNameFilter = null,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        return await Database(db)
            .GetForeignKeyConstraintsAsync(db, schemaName, tableName, constraintNameFilter, tx, cancellationToken)
            .ConfigureAwait(false);
    }

    /// <summary>
    /// Gets the foreign key constraint name on a specific column.
    /// </summary>
    /// <typeparam name="T">The type representing the table.</typeparam>
    /// <param name="db">The database connection.</param>
    /// <param name="columnName">The column name.</param>
    /// <param name="tx">The transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The foreign key constraint name if it exists, otherwise null.</returns>
    public static Task<string?> GetForeignKeyConstraintNameOnColumnAsync<T>(
        this IDbConnection db,
        string columnName,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    ) => db.GetForeignKeyConstraintNameOnColumnAsync(
            typeof(T),
            columnName,
            tx,
            cancellationToken
        );

    /// <summary>
    /// Gets the foreign key constraint name on a specific column.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="type">The type representing the table.</param>
    /// <param name="columnName">The column name.</param>
    /// <param name="tx">The transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The foreign key constraint name if it exists, otherwise null.</returns>
    public static async Task<string?> GetForeignKeyConstraintNameOnColumnAsync(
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
            .GetForeignKeyConstraintNameOnColumnAsync(db, schemaName, tableName, columnName, tx, cancellationToken)
            .ConfigureAwait(false);
    }

    /// <summary>
    /// Gets the foreign key constraint name on a specific column.
    /// </summary>
    /// <typeparam name="T">The type representing the table.</typeparam>
    /// <param name="db">The database connection.</param>
    /// <param name="columnExpression">An expression representing the column.</param>
    /// <param name="tx">The transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The foreign key constraint name if it exists, otherwise null.</returns>
    public static async Task<string?> GetForeignKeyConstraintNameOnColumnAsync<T>(
        this IDbConnection db,
        Expression<Func<T, object>> columnExpression,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        var (schemaName, tableName) = DmTableFactory.GetTableName(typeof(T));
        return await Database(db)
            .GetForeignKeyConstraintNameOnColumnAsync(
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
    /// Gets the foreign key constraint name on a specific column.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="schemaName">The schema name.</param>
    /// <param name="tableName">The table name.</param>
    /// <param name="columnName">The column name.</param>
    /// <param name="tx">The transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The foreign key constraint name if it exists, otherwise null.</returns>
    public static async Task<string?> GetForeignKeyConstraintNameOnColumnAsync(
        this IDbConnection db,
        string? schemaName,
        string tableName,
        string columnName,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        return await Database(db)
            .GetForeignKeyConstraintNameOnColumnAsync(db, schemaName, tableName, columnName, tx, cancellationToken)
            .ConfigureAwait(false);
    }

    /// <summary>
    /// Gets the foreign key constraint names.
    /// </summary>
    /// <typeparam name="T">The type representing the table.</typeparam>
    /// <param name="db">The database connection.</param>
    /// <param name="constraintNameFilter">The constraint name filter.</param>
    /// <param name="tx">The transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>A list of foreign key constraint names.</returns>
    public static Task<List<string>> GetForeignKeyConstraintNamesAsync<T>(
        this IDbConnection db,
        string? constraintNameFilter = null,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    ) => db.GetForeignKeyConstraintNamesAsync(
            typeof(T),
            constraintNameFilter,
            tx,
            cancellationToken
        );

    /// <summary>
    /// Gets the foreign key constraint names.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="type">The type representing the table.</param>
    /// <param name="constraintNameFilter">The constraint name filter.</param>
    /// <param name="tx">The transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>A list of foreign key constraint names.</returns>
    public static async Task<List<string>> GetForeignKeyConstraintNamesAsync(
        this IDbConnection db,
        Type type,
        string? constraintNameFilter = null,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        ArgumentNullException.ThrowIfNull(type);
        var (schemaName, tableName) = DmTableFactory.GetTableName(type);
        return await Database(db)
            .GetForeignKeyConstraintNamesAsync(db, schemaName, tableName, constraintNameFilter, tx, cancellationToken)
            .ConfigureAwait(false);
    }

    /// <summary>
    /// Gets the foreign key constraint names.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="schemaName">The schema name.</param>
    /// <param name="tableName">The table name.</param>
    /// <param name="constraintNameFilter">The constraint name filter.</param>
    /// <param name="tx">The transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>A list of foreign key constraint names.</returns>
    // Ahead of the (Type, filter) overload, so that GetForeignKeyConstraintNamesAsync(null, "table") stays this one.
    [OverloadResolutionPriority(1)]
    public static async Task<List<string>> GetForeignKeyConstraintNamesAsync(
        this IDbConnection db,
        string? schemaName,
        string tableName,
        string? constraintNameFilter = null,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        return await Database(db)
            .GetForeignKeyConstraintNamesAsync(db, schemaName, tableName, constraintNameFilter, tx, cancellationToken)
            .ConfigureAwait(false);
    }

    /// <summary>
    /// Drops the foreign key constraint on a specific column if it exists.
    /// </summary>
    /// <typeparam name="T">The type representing the table.</typeparam>
    /// <param name="db">The database connection.</param>
    /// <param name="columnName">The column name.</param>
    /// <param name="tx">The transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>True if the foreign key constraint was dropped, otherwise false.</returns>
    public static Task<bool> DropForeignKeyConstraintOnColumnIfExistsAsync<T>(
        this IDbConnection db,
        string columnName,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    ) => db.DropForeignKeyConstraintOnColumnIfExistsAsync(
            typeof(T),
            columnName,
            tx,
            cancellationToken
        );

    /// <summary>
    /// Drops the foreign key constraint on a specific column if it exists.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="type">The type representing the table.</param>
    /// <param name="columnName">The column name.</param>
    /// <param name="tx">The transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>True if the foreign key constraint was dropped, otherwise false.</returns>
    public static async Task<bool> DropForeignKeyConstraintOnColumnIfExistsAsync(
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
            .DropForeignKeyConstraintOnColumnIfExistsAsync(db, schemaName, tableName, columnName, tx, cancellationToken)
            .ConfigureAwait(false);
    }

    /// <summary>
    /// Drops the foreign key constraint on a specific column if it exists.
    /// </summary>
    /// <typeparam name="T">The type representing the table.</typeparam>
    /// <param name="db">The database connection.</param>
    /// <param name="columnExpression">An expression representing the column.</param>
    /// <param name="tx">The transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>True if the foreign key constraint was dropped, otherwise false.</returns>
    public static async Task<bool> DropForeignKeyConstraintOnColumnIfExistsAsync<T>(
        this IDbConnection db,
        Expression<Func<T, object>> columnExpression,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        var (schemaName, tableName) = DmTableFactory.GetTableName(typeof(T));
        return await Database(db)
            .DropForeignKeyConstraintOnColumnIfExistsAsync(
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
    /// Drops the foreign key constraint on a specific column if it exists.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="schemaName">The schema name.</param>
    /// <param name="tableName">The table name.</param>
    /// <param name="columnName">The column name.</param>
    /// <param name="tx">The transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>True if the foreign key constraint was dropped, otherwise false.</returns>
    public static async Task<bool> DropForeignKeyConstraintOnColumnIfExistsAsync(
        this IDbConnection db,
        string? schemaName,
        string tableName,
        string columnName,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        return await Database(db)
            .DropForeignKeyConstraintOnColumnIfExistsAsync(db, schemaName, tableName, columnName, tx, cancellationToken)
            .ConfigureAwait(false);
    }

    /// <summary>
    /// Drops the foreign key constraint if it exists.
    /// </summary>
    /// <typeparam name="T">The type representing the table.</typeparam>
    /// <param name="db">The database connection.</param>
    /// <param name="constraintName">The constraint name.</param>
    /// <param name="tx">The transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>True if the foreign key constraint was dropped, otherwise false.</returns>
    public static Task<bool> DropForeignKeyConstraintIfExistsAsync<T>(
        this IDbConnection db,
        string constraintName,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    ) => db.DropForeignKeyConstraintIfExistsAsync(
            typeof(T),
            constraintName,
            tx,
            cancellationToken
        );

    /// <summary>
    /// Drops the foreign key constraint if it exists.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="type">The type representing the table.</param>
    /// <param name="constraintName">The constraint name.</param>
    /// <param name="tx">The transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>True if the foreign key constraint was dropped, otherwise false.</returns>
    public static async Task<bool> DropForeignKeyConstraintIfExistsAsync(
        this IDbConnection db,
        Type type,
        string constraintName,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        ArgumentNullException.ThrowIfNull(type);
        var (schemaName, tableName) = DmTableFactory.GetTableName(type);
        return await Database(db)
            .DropForeignKeyConstraintIfExistsAsync(db, schemaName, tableName, constraintName, tx, cancellationToken)
            .ConfigureAwait(false);
    }

    /// <summary>
    /// Drops the foreign key constraint if it exists.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="schemaName">The schema name.</param>
    /// <param name="tableName">The table name.</param>
    /// <param name="constraintName">The constraint name.</param>
    /// <param name="tx">The transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>True if the foreign key constraint was dropped, otherwise false.</returns>
    public static async Task<bool> DropForeignKeyConstraintIfExistsAsync(
        this IDbConnection db,
        string? schemaName,
        string tableName,
        string constraintName,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        return await Database(db)
            .DropForeignKeyConstraintIfExistsAsync(db, schemaName, tableName, constraintName, tx, cancellationToken)
            .ConfigureAwait(false);
    }

    /// <summary>
    /// Renames a foreign key constraint if it exists.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="schemaName">The schema name.</param>
    /// <param name="tableName">The table name.</param>
    /// <param name="constraintName">The current name.</param>
    /// <param name="newConstraintName">The new name.</param>
    /// <param name="tx">The transaction to use, or null.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>True if it was renamed; false if it does not exist, or the new name is already taken.</returns>
    public static async Task<bool> RenameForeignKeyConstraintIfExistsAsync(
        this IDbConnection db,
        string? schemaName,
        string tableName,
        string constraintName,
        string newConstraintName,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        return await Database(db)
            .RenameForeignKeyConstraintIfExistsAsync(db, schemaName, tableName, constraintName, newConstraintName, tx, cancellationToken)
            .ConfigureAwait(false);
    }

    /// <summary>
    /// Renames a foreign key constraint if it exists.
    /// </summary>
    /// <typeparam name="T">The type representing the table.</typeparam>
    /// <param name="db">The database connection.</param>
    /// <param name="constraintName">The current name.</param>
    /// <param name="newConstraintName">The new name.</param>
    /// <param name="tx">The transaction to use, or null.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>True if it was renamed; false if it does not exist, or the new name is already taken.</returns>
    public static Task<bool> RenameForeignKeyConstraintIfExistsAsync<T>(
        this IDbConnection db,
        string constraintName,
        string newConstraintName,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    ) => db.RenameForeignKeyConstraintIfExistsAsync(
            typeof(T),
            constraintName,
            newConstraintName,
            tx,
            cancellationToken
        );

    /// <summary>
    /// Renames a foreign key constraint if it exists.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="type">The type representing the table.</param>
    /// <param name="constraintName">The current name.</param>
    /// <param name="newConstraintName">The new name.</param>
    /// <param name="tx">The transaction to use, or null.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>True if it was renamed; false if it does not exist, or the new name is already taken.</returns>
    public static async Task<bool> RenameForeignKeyConstraintIfExistsAsync(
        this IDbConnection db,
        Type type,
        string constraintName,
        string newConstraintName,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        ArgumentNullException.ThrowIfNull(type);
        var (schemaName, tableName) = DmTableFactory.GetTableName(type);
        return await Database(db)
            .RenameForeignKeyConstraintIfExistsAsync(db, schemaName, tableName, constraintName, newConstraintName, tx, cancellationToken)
            .ConfigureAwait(false);
    }

    #endregion // IDatabaseForeignKeyConstraintMethods
}

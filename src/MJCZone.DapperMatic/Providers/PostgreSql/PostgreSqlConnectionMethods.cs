using System.Data;
using System.Runtime.CompilerServices;
using MJCZone.DapperMatic.DataAnnotations;
using MJCZone.DapperMatic.Models;
using MJCZone.DapperMatic.Providers.Base;

namespace MJCZone.DapperMatic.Providers.PostgreSql;

/// <summary>
/// What only PostgreSQL can do, for one connection. Get it with <c>db.PostgreSql()</c>.
/// </summary>
public sealed class PostgreSqlConnectionMethods : DatabaseConnectionMethodsWithFunctions<DmPostgreSqlTrigger, DmPostgreSqlFunction>
{
    private readonly IDbConnection _db;
    private readonly IPostgreSqlMethods _methods;

    /// <summary>
    /// Initializes a new instance of the <see cref="PostgreSqlConnectionMethods"/> class.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="methods">The PostgreSQL methods.</param>
    internal PostgreSqlConnectionMethods(IDbConnection db, IPostgreSqlMethods methods)
        : base(db, methods)
    {
        _db = db;
        _methods = methods;
    }

    /// <summary>
    /// Creates an index if it does not exist, and can build it while other connections keep writing to the table.
    /// </summary>
    /// <typeparam name="T">The type representing the table.</typeparam>
    /// <param name="index">The index: a <see cref="DmPostgreSqlIndex"/>, or a <see cref="DmIndex"/>.</param>
    /// <param name="isConcurrent">
    /// Whether to build the index with <c>CONCURRENTLY</c>. That takes longer, but does not block writes. PostgreSQL refuses it in a
    /// transaction. When the build fails, DapperMatic drops the incomplete index that PostgreSQL leaves.
    /// </param>
    /// <param name="tx">The database transaction, which must be null when <paramref name="isConcurrent"/> is true.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns><c>true</c> if the index was created; otherwise, <c>false</c>.</returns>
    /// <remarks>The index is created on the table of the type, whatever table it names itself.</remarks>
    public Task<bool> CreateIndexIfNotExistsAsync<T>(
        DmIndex index,
        bool isConcurrent = false,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    ) => CreateIndexIfNotExistsAsync(typeof(T), index, isConcurrent, tx, cancellationToken);

    /// <summary>
    /// Creates an index if it does not exist, and can build it while other connections keep writing to the table.
    /// </summary>
    /// <param name="type">The type representing the table.</param>
    /// <param name="index">The index: a <see cref="DmPostgreSqlIndex"/>, or a <see cref="DmIndex"/>.</param>
    /// <param name="isConcurrent">
    /// Whether to build the index with <c>CONCURRENTLY</c>. That takes longer, but does not block writes. PostgreSQL refuses it in a
    /// transaction. When the build fails, DapperMatic drops the incomplete index that PostgreSQL leaves.
    /// </param>
    /// <param name="tx">The database transaction, which must be null when <paramref name="isConcurrent"/> is true.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns><c>true</c> if the index was created; otherwise, <c>false</c>.</returns>
    /// <remarks>The index is created on the table of the type, whatever table it names itself.</remarks>
    public Task<bool> CreateIndexIfNotExistsAsync(
        Type type,
        DmIndex index,
        bool isConcurrent = false,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        ArgumentNullException.ThrowIfNull(index);
        var (schemaName, tableName) = DmTableFactory.GetTableName(type);
        var copy = index.With(index.Columns, index.IncludedColumns, index.Condition);
        copy.SchemaName = schemaName;
        copy.TableName = tableName;
        return CreateIndexIfNotExistsAsync(copy, isConcurrent, tx, cancellationToken);
    }

    /// <summary>
    /// Creates an index if it does not exist, and can build it while other connections keep writing to the table.
    /// </summary>
    /// <param name="index">The index: a <see cref="DmPostgreSqlIndex"/>, or a <see cref="DmIndex"/>.</param>
    /// <param name="isConcurrent">
    /// Whether to build the index with <c>CONCURRENTLY</c>. That takes longer, but does not block writes. PostgreSQL refuses it in a
    /// transaction. When the build fails, DapperMatic drops the incomplete index that PostgreSQL leaves.
    /// </param>
    /// <param name="tx">The database transaction, which must be null when <paramref name="isConcurrent"/> is true.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns><c>true</c> if the index was created; otherwise, <c>false</c>.</returns>
    public Task<bool> CreateIndexIfNotExistsAsync(
        DmIndex index,
        bool isConcurrent = false,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    ) => _methods.CreateIndexIfNotExistsAsync(_db, index, isConcurrent, tx, cancellationToken);

    /// <summary>
    /// Checks whether a table has an exclusion constraint.
    /// </summary>
    /// <typeparam name="T">The type representing the table.</typeparam>
    /// <param name="constraintName">The name of the constraint.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns><c>true</c> if the constraint exists; otherwise, <c>false</c>.</returns>
    public Task<bool> DoesExclusionConstraintExistAsync<T>(
        string constraintName,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    ) => DoesExclusionConstraintExistAsync(typeof(T), constraintName, tx, cancellationToken);

    /// <summary>
    /// Checks whether a table has an exclusion constraint.
    /// </summary>
    /// <param name="type">The type representing the table.</param>
    /// <param name="constraintName">The name of the constraint.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns><c>true</c> if the constraint exists; otherwise, <c>false</c>.</returns>
    public Task<bool> DoesExclusionConstraintExistAsync(
        Type type,
        string constraintName,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        var (schemaName, tableName) = DmTableFactory.GetTableName(type);
        return DoesExclusionConstraintExistAsync(schemaName, tableName, constraintName, tx, cancellationToken);
    }

    /// <summary>
    /// Checks whether a table has an exclusion constraint.
    /// </summary>
    /// <param name="schemaName">The schema name.</param>
    /// <param name="tableName">The table name.</param>
    /// <param name="constraintName">The name of the constraint.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns><c>true</c> if the constraint exists; otherwise, <c>false</c>.</returns>
    public Task<bool> DoesExclusionConstraintExistAsync(
        string? schemaName,
        string tableName,
        string constraintName,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    ) => _methods.DoesExclusionConstraintExistAsync(_db, schemaName, tableName, constraintName, tx, cancellationToken);

    /// <summary>
    /// Gets the names of the exclusion constraints on a table.
    /// </summary>
    /// <typeparam name="T">The type representing the table.</typeparam>
    /// <param name="constraintNameFilter">An optional filter, where <c>*</c> matches any text.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The names, as they are stored.</returns>
    public Task<List<string>> GetExclusionConstraintNamesAsync<T>(
        string? constraintNameFilter = null,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    ) => GetExclusionConstraintNamesAsync(typeof(T), constraintNameFilter, tx, cancellationToken);

    /// <summary>
    /// Gets the names of the exclusion constraints on a table.
    /// </summary>
    /// <param name="type">The type representing the table.</param>
    /// <param name="constraintNameFilter">An optional filter, where <c>*</c> matches any text.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The names, as they are stored.</returns>
    public Task<List<string>> GetExclusionConstraintNamesAsync(
        Type type,
        string? constraintNameFilter = null,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        var (schemaName, tableName) = DmTableFactory.GetTableName(type);
        return GetExclusionConstraintNamesAsync(schemaName, tableName, constraintNameFilter, tx, cancellationToken);
    }

    /// <summary>
    /// Gets the names of the exclusion constraints on a table.
    /// </summary>
    /// <param name="schemaName">The schema name.</param>
    /// <param name="tableName">The table name.</param>
    /// <param name="constraintNameFilter">An optional filter, where <c>*</c> matches any text.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The names, as they are stored.</returns>
    [OverloadResolutionPriority(1)]
    public Task<List<string>> GetExclusionConstraintNamesAsync(
        string? schemaName,
        string tableName,
        string? constraintNameFilter = null,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    ) => _methods.GetExclusionConstraintNamesAsync(_db, schemaName, tableName, constraintNameFilter, tx, cancellationToken);

    /// <summary>
    /// Gets the exclusion constraints on a table.
    /// </summary>
    /// <typeparam name="T">The type representing the table.</typeparam>
    /// <param name="constraintNameFilter">An optional filter, where <c>*</c> matches any text.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The constraints, as PostgreSQL writes them.</returns>
    public Task<List<DmPostgreSqlExclusionConstraint>> GetExclusionConstraintsAsync<T>(
        string? constraintNameFilter = null,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    ) => GetExclusionConstraintsAsync(typeof(T), constraintNameFilter, tx, cancellationToken);

    /// <summary>
    /// Gets the exclusion constraints on a table.
    /// </summary>
    /// <param name="type">The type representing the table.</param>
    /// <param name="constraintNameFilter">An optional filter, where <c>*</c> matches any text.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The constraints, as PostgreSQL writes them.</returns>
    public Task<List<DmPostgreSqlExclusionConstraint>> GetExclusionConstraintsAsync(
        Type type,
        string? constraintNameFilter = null,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        var (schemaName, tableName) = DmTableFactory.GetTableName(type);
        return GetExclusionConstraintsAsync(schemaName, tableName, constraintNameFilter, tx, cancellationToken);
    }

    /// <summary>
    /// Gets the exclusion constraints on a table.
    /// </summary>
    /// <param name="schemaName">The schema name.</param>
    /// <param name="tableName">The table name.</param>
    /// <param name="constraintNameFilter">An optional filter, where <c>*</c> matches any text.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The constraints, as PostgreSQL writes them.</returns>
    [OverloadResolutionPriority(1)]
    public Task<List<DmPostgreSqlExclusionConstraint>> GetExclusionConstraintsAsync(
        string? schemaName,
        string tableName,
        string? constraintNameFilter = null,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    ) => _methods.GetExclusionConstraintsAsync(_db, schemaName, tableName, constraintNameFilter, tx, cancellationToken);

    /// <summary>
    /// Gets an exclusion constraint.
    /// </summary>
    /// <typeparam name="T">The type representing the table.</typeparam>
    /// <param name="constraintName">The name of the constraint.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The constraint, as PostgreSQL writes it, or null if it does not exist.</returns>
    public Task<DmPostgreSqlExclusionConstraint?> GetExclusionConstraintAsync<T>(
        string constraintName,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    ) => GetExclusionConstraintAsync(typeof(T), constraintName, tx, cancellationToken);

    /// <summary>
    /// Gets an exclusion constraint.
    /// </summary>
    /// <param name="type">The type representing the table.</param>
    /// <param name="constraintName">The name of the constraint.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The constraint, as PostgreSQL writes it, or null if it does not exist.</returns>
    public Task<DmPostgreSqlExclusionConstraint?> GetExclusionConstraintAsync(
        Type type,
        string constraintName,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        var (schemaName, tableName) = DmTableFactory.GetTableName(type);
        return GetExclusionConstraintAsync(schemaName, tableName, constraintName, tx, cancellationToken);
    }

    /// <summary>
    /// Gets an exclusion constraint.
    /// </summary>
    /// <param name="schemaName">The schema name.</param>
    /// <param name="tableName">The table name.</param>
    /// <param name="constraintName">The name of the constraint.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The constraint, as PostgreSQL writes it, or null if it does not exist.</returns>
    public Task<DmPostgreSqlExclusionConstraint?> GetExclusionConstraintAsync(
        string? schemaName,
        string tableName,
        string constraintName,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    ) => _methods.GetExclusionConstraintAsync(_db, schemaName, tableName, constraintName, tx, cancellationToken);

    /// <summary>
    /// Creates an exclusion constraint. PostgreSQL refuses it when rows in the table break it.
    /// </summary>
    /// <typeparam name="T">The type representing the table.</typeparam>
    /// <param name="constraint">The constraint.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns><c>true</c> if the constraint was created; otherwise, <c>false</c>.</returns>
    public Task<bool> CreateExclusionConstraintIfNotExistsAsync<T>(
        DmPostgreSqlExclusionConstraint constraint,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    ) => CreateExclusionConstraintIfNotExistsAsync(typeof(T), constraint, tx, cancellationToken);

    /// <summary>
    /// Creates an exclusion constraint. PostgreSQL refuses it when rows in the table break it.
    /// </summary>
    /// <param name="type">The type representing the table.</param>
    /// <param name="constraint">The constraint.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns><c>true</c> if the constraint was created; otherwise, <c>false</c>.</returns>
    public Task<bool> CreateExclusionConstraintIfNotExistsAsync(
        Type type,
        DmPostgreSqlExclusionConstraint constraint,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        var (schemaName, tableName) = DmTableFactory.GetTableName(type);
        return CreateExclusionConstraintIfNotExistsAsync(schemaName, tableName, constraint, tx, cancellationToken);
    }

    /// <summary>
    /// Creates an exclusion constraint. PostgreSQL refuses it when rows in the table break it.
    /// </summary>
    /// <param name="schemaName">The schema name.</param>
    /// <param name="tableName">The table name.</param>
    /// <param name="constraint">The constraint.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns><c>true</c> if the constraint was created; otherwise, <c>false</c>.</returns>
    public Task<bool> CreateExclusionConstraintIfNotExistsAsync(
        string? schemaName,
        string tableName,
        DmPostgreSqlExclusionConstraint constraint,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    ) => _methods.CreateExclusionConstraintIfNotExistsAsync(_db, schemaName, tableName, constraint, tx, cancellationToken);

    /// <summary>
    /// Creates an exclusion constraint. PostgreSQL refuses it when rows in the table break it.
    /// </summary>
    /// <typeparam name="T">The type representing the table.</typeparam>
    /// <param name="constraintName">The name of the constraint.</param>
    /// <param name="definition">What follows <c>EXCLUDE</c> in SQL, such as <c>USING gist (room_id WITH =, during WITH &amp;&amp;)</c>.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns><c>true</c> if the constraint was created; otherwise, <c>false</c>.</returns>
    public Task<bool> CreateExclusionConstraintIfNotExistsAsync<T>(
        string constraintName,
        string definition,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    ) => CreateExclusionConstraintIfNotExistsAsync(typeof(T), constraintName, definition, tx, cancellationToken);

    /// <summary>
    /// Creates an exclusion constraint. PostgreSQL refuses it when rows in the table break it.
    /// </summary>
    /// <param name="type">The type representing the table.</param>
    /// <param name="constraintName">The name of the constraint.</param>
    /// <param name="definition">What follows <c>EXCLUDE</c> in SQL, such as <c>USING gist (room_id WITH =, during WITH &amp;&amp;)</c>.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns><c>true</c> if the constraint was created; otherwise, <c>false</c>.</returns>
    public Task<bool> CreateExclusionConstraintIfNotExistsAsync(
        Type type,
        string constraintName,
        string definition,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        var (schemaName, tableName) = DmTableFactory.GetTableName(type);
        return CreateExclusionConstraintIfNotExistsAsync(schemaName, tableName, constraintName, definition, tx, cancellationToken);
    }

    /// <summary>
    /// Creates an exclusion constraint. PostgreSQL refuses it when rows in the table break it.
    /// </summary>
    /// <param name="schemaName">The schema name.</param>
    /// <param name="tableName">The table name.</param>
    /// <param name="constraintName">The name of the constraint.</param>
    /// <param name="definition">What follows <c>EXCLUDE</c> in SQL, such as <c>USING gist (room_id WITH =, during WITH &amp;&amp;)</c>.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns><c>true</c> if the constraint was created; otherwise, <c>false</c>.</returns>
    public Task<bool> CreateExclusionConstraintIfNotExistsAsync(
        string? schemaName,
        string tableName,
        string constraintName,
        string definition,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    ) => _methods.CreateExclusionConstraintIfNotExistsAsync(_db, schemaName, tableName, constraintName, definition, tx, cancellationToken);

    /// <summary>
    /// Replaces the exclusion constraint with the same name, in one transaction.
    /// </summary>
    /// <typeparam name="T">The type representing the table.</typeparam>
    /// <param name="constraint">The constraint as it should be.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns><c>true</c> if the constraint exists; otherwise, <c>false</c>.</returns>
    public Task<bool> AlterExclusionConstraintIfExistsAsync<T>(
        DmPostgreSqlExclusionConstraint constraint,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    ) => AlterExclusionConstraintIfExistsAsync(typeof(T), constraint, tx, cancellationToken);

    /// <summary>
    /// Replaces the exclusion constraint with the same name, in one transaction.
    /// </summary>
    /// <param name="type">The type representing the table.</param>
    /// <param name="constraint">The constraint as it should be.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns><c>true</c> if the constraint exists; otherwise, <c>false</c>.</returns>
    public Task<bool> AlterExclusionConstraintIfExistsAsync(
        Type type,
        DmPostgreSqlExclusionConstraint constraint,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        var (schemaName, tableName) = DmTableFactory.GetTableName(type);
        return AlterExclusionConstraintIfExistsAsync(schemaName, tableName, constraint, tx, cancellationToken);
    }

    /// <summary>
    /// Replaces the exclusion constraint with the same name, in one transaction.
    /// </summary>
    /// <param name="schemaName">The schema name.</param>
    /// <param name="tableName">The table name.</param>
    /// <param name="constraint">The constraint as it should be.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns><c>true</c> if the constraint exists; otherwise, <c>false</c>.</returns>
    public Task<bool> AlterExclusionConstraintIfExistsAsync(
        string? schemaName,
        string tableName,
        DmPostgreSqlExclusionConstraint constraint,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    ) => _methods.AlterExclusionConstraintIfExistsAsync(_db, schemaName, tableName, constraint, tx, cancellationToken);

    /// <summary>
    /// Renames an exclusion constraint.
    /// </summary>
    /// <typeparam name="T">The type representing the table.</typeparam>
    /// <param name="constraintName">The name of the constraint.</param>
    /// <param name="newConstraintName">The new name.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns><c>true</c> if the constraint was renamed; otherwise, <c>false</c>.</returns>
    public Task<bool> RenameExclusionConstraintIfExistsAsync<T>(
        string constraintName,
        string newConstraintName,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    ) => RenameExclusionConstraintIfExistsAsync(typeof(T), constraintName, newConstraintName, tx, cancellationToken);

    /// <summary>
    /// Renames an exclusion constraint.
    /// </summary>
    /// <param name="type">The type representing the table.</param>
    /// <param name="constraintName">The name of the constraint.</param>
    /// <param name="newConstraintName">The new name.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns><c>true</c> if the constraint was renamed; otherwise, <c>false</c>.</returns>
    public Task<bool> RenameExclusionConstraintIfExistsAsync(
        Type type,
        string constraintName,
        string newConstraintName,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        var (schemaName, tableName) = DmTableFactory.GetTableName(type);
        return RenameExclusionConstraintIfExistsAsync(schemaName, tableName, constraintName, newConstraintName, tx, cancellationToken);
    }

    /// <summary>
    /// Renames an exclusion constraint.
    /// </summary>
    /// <param name="schemaName">The schema name.</param>
    /// <param name="tableName">The table name.</param>
    /// <param name="constraintName">The name of the constraint.</param>
    /// <param name="newConstraintName">The new name.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns><c>true</c> if the constraint was renamed; otherwise, <c>false</c>.</returns>
    public Task<bool> RenameExclusionConstraintIfExistsAsync(
        string? schemaName,
        string tableName,
        string constraintName,
        string newConstraintName,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    ) => _methods.RenameExclusionConstraintIfExistsAsync(_db, schemaName, tableName, constraintName, newConstraintName, tx, cancellationToken);

    /// <summary>
    /// Drops an exclusion constraint.
    /// </summary>
    /// <typeparam name="T">The type representing the table.</typeparam>
    /// <param name="constraintName">The name of the constraint.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns><c>true</c> if the constraint was dropped; otherwise, <c>false</c>.</returns>
    public Task<bool> DropExclusionConstraintIfExistsAsync<T>(
        string constraintName,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    ) => DropExclusionConstraintIfExistsAsync(typeof(T), constraintName, tx, cancellationToken);

    /// <summary>
    /// Drops an exclusion constraint.
    /// </summary>
    /// <param name="type">The type representing the table.</param>
    /// <param name="constraintName">The name of the constraint.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns><c>true</c> if the constraint was dropped; otherwise, <c>false</c>.</returns>
    public Task<bool> DropExclusionConstraintIfExistsAsync(
        Type type,
        string constraintName,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        var (schemaName, tableName) = DmTableFactory.GetTableName(type);
        return DropExclusionConstraintIfExistsAsync(schemaName, tableName, constraintName, tx, cancellationToken);
    }

    /// <summary>
    /// Drops an exclusion constraint.
    /// </summary>
    /// <param name="schemaName">The schema name.</param>
    /// <param name="tableName">The table name.</param>
    /// <param name="constraintName">The name of the constraint.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns><c>true</c> if the constraint was dropped; otherwise, <c>false</c>.</returns>
    public Task<bool> DropExclusionConstraintIfExistsAsync(
        string? schemaName,
        string tableName,
        string constraintName,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    ) => _methods.DropExclusionConstraintIfExistsAsync(_db, schemaName, tableName, constraintName, tx, cancellationToken);

    /// <summary>
    /// Checks whether a table has a policy.
    /// </summary>
    /// <typeparam name="T">The type representing the table.</typeparam>
    /// <param name="policyName">The name of the policy.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns><c>true</c> if the policy exists; otherwise, <c>false</c>.</returns>
    public Task<bool> DoesPolicyExistAsync<T>(
        string policyName,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    ) => DoesPolicyExistAsync(typeof(T), policyName, tx, cancellationToken);

    /// <summary>
    /// Checks whether a table has a policy.
    /// </summary>
    /// <param name="type">The type representing the table.</param>
    /// <param name="policyName">The name of the policy.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns><c>true</c> if the policy exists; otherwise, <c>false</c>.</returns>
    public Task<bool> DoesPolicyExistAsync(
        Type type,
        string policyName,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        var (schemaName, tableName) = DmTableFactory.GetTableName(type);
        return DoesPolicyExistAsync(schemaName, tableName, policyName, tx, cancellationToken);
    }

    /// <summary>
    /// Checks whether a table has a policy.
    /// </summary>
    /// <param name="schemaName">The schema name.</param>
    /// <param name="tableName">The table name.</param>
    /// <param name="policyName">The name of the policy.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns><c>true</c> if the policy exists; otherwise, <c>false</c>.</returns>
    public Task<bool> DoesPolicyExistAsync(
        string? schemaName,
        string tableName,
        string policyName,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    ) => _methods.DoesPolicyExistAsync(_db, schemaName, tableName, policyName, tx, cancellationToken);

    /// <summary>
    /// Gets the names of the policies on a table.
    /// </summary>
    /// <typeparam name="T">The type representing the table.</typeparam>
    /// <param name="policyNameFilter">An optional filter, where <c>*</c> matches any text.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The names, as they are stored.</returns>
    public Task<List<string>> GetPolicyNamesAsync<T>(
        string? policyNameFilter = null,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    ) => GetPolicyNamesAsync(typeof(T), policyNameFilter, tx, cancellationToken);

    /// <summary>
    /// Gets the names of the policies on a table.
    /// </summary>
    /// <param name="type">The type representing the table.</param>
    /// <param name="policyNameFilter">An optional filter, where <c>*</c> matches any text.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The names, as they are stored.</returns>
    public Task<List<string>> GetPolicyNamesAsync(
        Type type,
        string? policyNameFilter = null,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        var (schemaName, tableName) = DmTableFactory.GetTableName(type);
        return GetPolicyNamesAsync(schemaName, tableName, policyNameFilter, tx, cancellationToken);
    }

    /// <summary>
    /// Gets the names of the policies on a table.
    /// </summary>
    /// <param name="schemaName">The schema name.</param>
    /// <param name="tableName">The table name.</param>
    /// <param name="policyNameFilter">An optional filter, where <c>*</c> matches any text.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The names, as they are stored.</returns>
    // Ahead of the (Type, filter) overload, so that GetPolicyNamesAsync(null, "table") is this one
    [OverloadResolutionPriority(1)]
    public Task<List<string>> GetPolicyNamesAsync(
        string? schemaName,
        string tableName,
        string? policyNameFilter = null,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    ) => _methods.GetPolicyNamesAsync(_db, schemaName, tableName, policyNameFilter, tx, cancellationToken);

    /// <summary>
    /// Gets the policies on a table.
    /// </summary>
    /// <typeparam name="T">The type representing the table.</typeparam>
    /// <param name="policyNameFilter">An optional filter, where <c>*</c> matches any text.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The policies, with their conditions as PostgreSQL rewrote them.</returns>
    public Task<List<DmPostgreSqlPolicy>> GetPoliciesAsync<T>(
        string? policyNameFilter = null,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    ) => GetPoliciesAsync(typeof(T), policyNameFilter, tx, cancellationToken);

    /// <summary>
    /// Gets the policies on a table.
    /// </summary>
    /// <param name="type">The type representing the table.</param>
    /// <param name="policyNameFilter">An optional filter, where <c>*</c> matches any text.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The policies, with their conditions as PostgreSQL rewrote them.</returns>
    public Task<List<DmPostgreSqlPolicy>> GetPoliciesAsync(
        Type type,
        string? policyNameFilter = null,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        var (schemaName, tableName) = DmTableFactory.GetTableName(type);
        return GetPoliciesAsync(schemaName, tableName, policyNameFilter, tx, cancellationToken);
    }

    /// <summary>
    /// Gets the policies on a table.
    /// </summary>
    /// <param name="schemaName">The schema name.</param>
    /// <param name="tableName">The table name.</param>
    /// <param name="policyNameFilter">An optional filter, where <c>*</c> matches any text.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The policies, with their conditions as PostgreSQL rewrote them.</returns>
    // Ahead of the (Type, filter) overload, so that GetPoliciesAsync(null, "table") is this one
    [OverloadResolutionPriority(1)]
    public Task<List<DmPostgreSqlPolicy>> GetPoliciesAsync(
        string? schemaName,
        string tableName,
        string? policyNameFilter = null,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    ) => _methods.GetPoliciesAsync(_db, schemaName, tableName, policyNameFilter, tx, cancellationToken);

    /// <summary>
    /// Gets a policy.
    /// </summary>
    /// <typeparam name="T">The type representing the table.</typeparam>
    /// <param name="policyName">The name of the policy.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The policy, with its conditions as PostgreSQL rewrote them, or null if it does not exist.</returns>
    public Task<DmPostgreSqlPolicy?> GetPolicyAsync<T>(
        string policyName,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    ) => GetPolicyAsync(typeof(T), policyName, tx, cancellationToken);

    /// <summary>
    /// Gets a policy.
    /// </summary>
    /// <param name="type">The type representing the table.</param>
    /// <param name="policyName">The name of the policy.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The policy, with its conditions as PostgreSQL rewrote them, or null if it does not exist.</returns>
    public Task<DmPostgreSqlPolicy?> GetPolicyAsync(
        Type type,
        string policyName,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        var (schemaName, tableName) = DmTableFactory.GetTableName(type);
        return GetPolicyAsync(schemaName, tableName, policyName, tx, cancellationToken);
    }

    /// <summary>
    /// Gets a policy.
    /// </summary>
    /// <param name="schemaName">The schema name.</param>
    /// <param name="tableName">The table name.</param>
    /// <param name="policyName">The name of the policy.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The policy, with its conditions as PostgreSQL rewrote them, or null if it does not exist.</returns>
    public Task<DmPostgreSqlPolicy?> GetPolicyAsync(
        string? schemaName,
        string tableName,
        string policyName,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    ) => _methods.GetPolicyAsync(_db, schemaName, tableName, policyName, tx, cancellationToken);

    /// <summary>
    /// Creates a policy, and turns on row-level security for the table if it is off.
    /// </summary>
    /// <typeparam name="T">The type representing the table.</typeparam>
    /// <param name="policy">The policy.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns><c>true</c> if the policy was created; otherwise, <c>false</c>.</returns>
    public Task<bool> CreatePolicyIfNotExistsAsync<T>(
        DmPostgreSqlPolicy policy,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    ) => CreatePolicyIfNotExistsAsync(typeof(T), policy, tx, cancellationToken);

    /// <summary>
    /// Creates a policy, and turns on row-level security for the table if it is off.
    /// </summary>
    /// <param name="type">The type representing the table.</param>
    /// <param name="policy">The policy.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns><c>true</c> if the policy was created; otherwise, <c>false</c>.</returns>
    public Task<bool> CreatePolicyIfNotExistsAsync(
        Type type,
        DmPostgreSqlPolicy policy,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        var (schemaName, tableName) = DmTableFactory.GetTableName(type);
        return CreatePolicyIfNotExistsAsync(schemaName, tableName, policy, tx, cancellationToken);
    }

    /// <summary>
    /// Creates a policy, and turns on row-level security for the table if it is off.
    /// </summary>
    /// <param name="schemaName">The schema name.</param>
    /// <param name="tableName">The table name.</param>
    /// <param name="policy">The policy.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns><c>true</c> if the policy was created; otherwise, <c>false</c>.</returns>
    public Task<bool> CreatePolicyIfNotExistsAsync(
        string? schemaName,
        string tableName,
        DmPostgreSqlPolicy policy,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    ) => _methods.CreatePolicyIfNotExistsAsync(_db, schemaName, tableName, policy, tx, cancellationToken);

    /// <summary>
    /// Creates a policy, and turns on row-level security for the table if it is off.
    /// </summary>
    /// <typeparam name="T">The type representing the table.</typeparam>
    /// <param name="policyName">The name of the policy.</param>
    /// <param name="using">The condition that decides which existing rows a command can see.</param>
    /// <param name="withCheck">The condition that decides which new or changed rows a command can write.</param>
    /// <param name="command">The commands the policy applies to.</param>
    /// <param name="roles">The roles the policy applies to. None means every role.</param>
    /// <param name="isRestrictive">Whether the condition always applies.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns><c>true</c> if the policy was created; otherwise, <c>false</c>.</returns>
    public Task<bool> CreatePolicyIfNotExistsAsync<T>(
        string policyName,
        string? @using,
        string? withCheck = null,
        DmPostgreSqlPolicyCommand command = DmPostgreSqlPolicyCommand.All,
        IEnumerable<string>? roles = null,
        bool isRestrictive = false,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    ) => CreatePolicyIfNotExistsAsync(typeof(T), policyName, @using, withCheck, command, roles, isRestrictive, tx, cancellationToken);

    /// <summary>
    /// Creates a policy, and turns on row-level security for the table if it is off.
    /// </summary>
    /// <param name="type">The type representing the table.</param>
    /// <param name="policyName">The name of the policy.</param>
    /// <param name="using">The condition that decides which existing rows a command can see.</param>
    /// <param name="withCheck">The condition that decides which new or changed rows a command can write.</param>
    /// <param name="command">The commands the policy applies to.</param>
    /// <param name="roles">The roles the policy applies to. None means every role.</param>
    /// <param name="isRestrictive">Whether the condition always applies.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns><c>true</c> if the policy was created; otherwise, <c>false</c>.</returns>
    public Task<bool> CreatePolicyIfNotExistsAsync(
        Type type,
        string policyName,
        string? @using,
        string? withCheck = null,
        DmPostgreSqlPolicyCommand command = DmPostgreSqlPolicyCommand.All,
        IEnumerable<string>? roles = null,
        bool isRestrictive = false,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        var (schemaName, tableName) = DmTableFactory.GetTableName(type);
        return CreatePolicyIfNotExistsAsync(schemaName, tableName, policyName, @using, withCheck, command, roles, isRestrictive, tx, cancellationToken);
    }

    /// <summary>
    /// Creates a policy, and turns on row-level security for the table if it is off.
    /// </summary>
    /// <param name="schemaName">The schema name.</param>
    /// <param name="tableName">The table name.</param>
    /// <param name="policyName">The name of the policy.</param>
    /// <param name="using">The condition that decides which existing rows a command can see.</param>
    /// <param name="withCheck">The condition that decides which new or changed rows a command can write.</param>
    /// <param name="command">The commands the policy applies to.</param>
    /// <param name="roles">The roles the policy applies to. None means every role.</param>
    /// <param name="isRestrictive">Whether the condition always applies.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns><c>true</c> if the policy was created; otherwise, <c>false</c>.</returns>
    public Task<bool> CreatePolicyIfNotExistsAsync(
        string? schemaName,
        string tableName,
        string policyName,
        string? @using,
        string? withCheck = null,
        DmPostgreSqlPolicyCommand command = DmPostgreSqlPolicyCommand.All,
        IEnumerable<string>? roles = null,
        bool isRestrictive = false,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    ) => _methods.CreatePolicyIfNotExistsAsync(_db, schemaName, tableName, policyName, @using, withCheck, command, roles, isRestrictive, tx, cancellationToken);

    /// <summary>
    /// Changes the policy with the same name. A change that PostgreSQL has no command for drops the policy and creates it again, in one transaction.
    /// </summary>
    /// <typeparam name="T">The type representing the table.</typeparam>
    /// <param name="policy">The policy as it should be.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns><c>true</c> if the policy exists; otherwise, <c>false</c>.</returns>
    public Task<bool> AlterPolicyIfExistsAsync<T>(
        DmPostgreSqlPolicy policy,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    ) => AlterPolicyIfExistsAsync(typeof(T), policy, tx, cancellationToken);

    /// <summary>
    /// Changes the policy with the same name. A change that PostgreSQL has no command for drops the policy and creates it again, in one transaction.
    /// </summary>
    /// <param name="type">The type representing the table.</param>
    /// <param name="policy">The policy as it should be.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns><c>true</c> if the policy exists; otherwise, <c>false</c>.</returns>
    public Task<bool> AlterPolicyIfExistsAsync(
        Type type,
        DmPostgreSqlPolicy policy,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        var (schemaName, tableName) = DmTableFactory.GetTableName(type);
        return AlterPolicyIfExistsAsync(schemaName, tableName, policy, tx, cancellationToken);
    }

    /// <summary>
    /// Changes the policy with the same name. A change that PostgreSQL has no command for drops the policy and creates it again, in one transaction.
    /// </summary>
    /// <param name="schemaName">The schema name.</param>
    /// <param name="tableName">The table name.</param>
    /// <param name="policy">The policy as it should be.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns><c>true</c> if the policy exists; otherwise, <c>false</c>.</returns>
    public Task<bool> AlterPolicyIfExistsAsync(
        string? schemaName,
        string tableName,
        DmPostgreSqlPolicy policy,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    ) => _methods.AlterPolicyIfExistsAsync(_db, schemaName, tableName, policy, tx, cancellationToken);

    /// <summary>
    /// Renames a policy.
    /// </summary>
    /// <typeparam name="T">The type representing the table.</typeparam>
    /// <param name="policyName">The name of the policy.</param>
    /// <param name="newPolicyName">The new name.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns><c>true</c> if the policy was renamed; otherwise, <c>false</c>.</returns>
    public Task<bool> RenamePolicyIfExistsAsync<T>(
        string policyName,
        string newPolicyName,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    ) => RenamePolicyIfExistsAsync(typeof(T), policyName, newPolicyName, tx, cancellationToken);

    /// <summary>
    /// Renames a policy.
    /// </summary>
    /// <param name="type">The type representing the table.</param>
    /// <param name="policyName">The name of the policy.</param>
    /// <param name="newPolicyName">The new name.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns><c>true</c> if the policy was renamed; otherwise, <c>false</c>.</returns>
    public Task<bool> RenamePolicyIfExistsAsync(
        Type type,
        string policyName,
        string newPolicyName,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        var (schemaName, tableName) = DmTableFactory.GetTableName(type);
        return RenamePolicyIfExistsAsync(schemaName, tableName, policyName, newPolicyName, tx, cancellationToken);
    }

    /// <summary>
    /// Renames a policy.
    /// </summary>
    /// <param name="schemaName">The schema name.</param>
    /// <param name="tableName">The table name.</param>
    /// <param name="policyName">The name of the policy.</param>
    /// <param name="newPolicyName">The new name.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns><c>true</c> if the policy was renamed; otherwise, <c>false</c>.</returns>
    public Task<bool> RenamePolicyIfExistsAsync(
        string? schemaName,
        string tableName,
        string policyName,
        string newPolicyName,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    ) => _methods.RenamePolicyIfExistsAsync(_db, schemaName, tableName, policyName, newPolicyName, tx, cancellationToken);

    /// <summary>
    /// Drops a policy. Row-level security stays on, so without any other policy the table shows no rows.
    /// </summary>
    /// <typeparam name="T">The type representing the table.</typeparam>
    /// <param name="policyName">The name of the policy.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns><c>true</c> if the policy was dropped; otherwise, <c>false</c>.</returns>
    public Task<bool> DropPolicyIfExistsAsync<T>(
        string policyName,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    ) => DropPolicyIfExistsAsync(typeof(T), policyName, tx, cancellationToken);

    /// <summary>
    /// Drops a policy. Row-level security stays on, so without any other policy the table shows no rows.
    /// </summary>
    /// <param name="type">The type representing the table.</param>
    /// <param name="policyName">The name of the policy.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns><c>true</c> if the policy was dropped; otherwise, <c>false</c>.</returns>
    public Task<bool> DropPolicyIfExistsAsync(
        Type type,
        string policyName,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        var (schemaName, tableName) = DmTableFactory.GetTableName(type);
        return DropPolicyIfExistsAsync(schemaName, tableName, policyName, tx, cancellationToken);
    }

    /// <summary>
    /// Drops a policy. Row-level security stays on, so without any other policy the table shows no rows.
    /// </summary>
    /// <param name="schemaName">The schema name.</param>
    /// <param name="tableName">The table name.</param>
    /// <param name="policyName">The name of the policy.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns><c>true</c> if the policy was dropped; otherwise, <c>false</c>.</returns>
    public Task<bool> DropPolicyIfExistsAsync(
        string? schemaName,
        string tableName,
        string policyName,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    ) => _methods.DropPolicyIfExistsAsync(_db, schemaName, tableName, policyName, tx, cancellationToken);

    /// <summary>
    /// Gets whether row-level security is on for a table.
    /// </summary>
    /// <typeparam name="T">The type representing the table.</typeparam>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>Whether the policies apply, and whether they also apply to the owner of the table.</returns>
    public Task<(bool IsEnabled, bool IsForced)> GetRowSecurityAsync<T>(
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    ) => GetRowSecurityAsync(typeof(T), tx, cancellationToken);

    /// <summary>
    /// Gets whether row-level security is on for a table.
    /// </summary>
    /// <param name="type">The type representing the table.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>Whether the policies apply, and whether they also apply to the owner of the table.</returns>
    public Task<(bool IsEnabled, bool IsForced)> GetRowSecurityAsync(
        Type type,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        var (schemaName, tableName) = DmTableFactory.GetTableName(type);
        return GetRowSecurityAsync(schemaName, tableName, tx, cancellationToken);
    }

    /// <summary>
    /// Gets whether row-level security is on for a table.
    /// </summary>
    /// <param name="schemaName">The schema name.</param>
    /// <param name="tableName">The table name.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>Whether the policies apply, and whether they also apply to the owner of the table.</returns>
    public Task<(bool IsEnabled, bool IsForced)> GetRowSecurityAsync(
        string? schemaName,
        string tableName,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    ) => _methods.GetRowSecurityAsync(_db, schemaName, tableName, tx, cancellationToken);

    /// <summary>
    /// Turns row-level security on or off for a table.
    /// </summary>
    /// <typeparam name="T">The type representing the table.</typeparam>
    /// <param name="isEnabled">Whether the policies apply. When this is <c>false</c>, every role with permissions on the table sees every row.</param>
    /// <param name="isForced">Whether the policies also apply to the owner of the table, or null to leave that as it is.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns><c>true</c> if anything changed; otherwise, <c>false</c>.</returns>
    public Task<bool> SetRowSecurityAsync<T>(
        bool isEnabled,
        bool? isForced = null,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    ) => SetRowSecurityAsync(typeof(T), isEnabled, isForced, tx, cancellationToken);

    /// <summary>
    /// Turns row-level security on or off for a table.
    /// </summary>
    /// <param name="type">The type representing the table.</param>
    /// <param name="isEnabled">Whether the policies apply. When this is <c>false</c>, every role with permissions on the table sees every row.</param>
    /// <param name="isForced">Whether the policies also apply to the owner of the table, or null to leave that as it is.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns><c>true</c> if anything changed; otherwise, <c>false</c>.</returns>
    public Task<bool> SetRowSecurityAsync(
        Type type,
        bool isEnabled,
        bool? isForced = null,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        var (schemaName, tableName) = DmTableFactory.GetTableName(type);
        return SetRowSecurityAsync(schemaName, tableName, isEnabled, isForced, tx, cancellationToken);
    }

    /// <summary>
    /// Turns row-level security on or off for a table.
    /// </summary>
    /// <param name="schemaName">The schema name.</param>
    /// <param name="tableName">The table name.</param>
    /// <param name="isEnabled">Whether the policies apply. When this is <c>false</c>, every role with permissions on the table sees every row.</param>
    /// <param name="isForced">Whether the policies also apply to the owner of the table, or null to leave that as it is.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns><c>true</c> if anything changed; otherwise, <c>false</c>.</returns>
    public Task<bool> SetRowSecurityAsync(
        string? schemaName,
        string tableName,
        bool isEnabled,
        bool? isForced = null,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    ) => _methods.SetRowSecurityAsync(_db, schemaName, tableName, isEnabled, isForced, tx, cancellationToken);

    /// <summary>
    /// Gives a role permissions on a table. The role can then also use the schema of the table, and the sequences of its columns when it can add rows.
    /// </summary>
    /// <typeparam name="T">The type representing the table.</typeparam>
    /// <param name="role">The role, exactly as it is named, or <c>PUBLIC</c> for every role.</param>
    /// <param name="privileges">The permissions.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns><c>true</c> if the role was missing any of them; otherwise, <c>false</c>.</returns>
    public Task<bool> GrantAsync<T>(
        string role,
        DmPostgreSqlTablePrivileges privileges,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    ) => GrantAsync(typeof(T), role, privileges, tx, cancellationToken);

    /// <summary>
    /// Gives a role permissions on a table. The role can then also use the schema of the table, and the sequences of its columns when it can add rows.
    /// </summary>
    /// <param name="type">The type representing the table.</param>
    /// <param name="role">The role, exactly as it is named, or <c>PUBLIC</c> for every role.</param>
    /// <param name="privileges">The permissions.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns><c>true</c> if the role was missing any of them; otherwise, <c>false</c>.</returns>
    public Task<bool> GrantAsync(
        Type type,
        string role,
        DmPostgreSqlTablePrivileges privileges,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        var (schemaName, tableName) = DmTableFactory.GetTableName(type);
        return GrantAsync(schemaName, tableName, role, privileges, tx, cancellationToken);
    }

    /// <summary>
    /// Gives a role permissions on a table. The role can then also use the schema of the table, and the sequences of its columns when it can add rows.
    /// </summary>
    /// <param name="schemaName">The schema name.</param>
    /// <param name="tableName">The table name.</param>
    /// <param name="role">The role, exactly as it is named, or <c>PUBLIC</c> for every role.</param>
    /// <param name="privileges">The permissions.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns><c>true</c> if the role was missing any of them; otherwise, <c>false</c>.</returns>
    public Task<bool> GrantAsync(
        string? schemaName,
        string tableName,
        string role,
        DmPostgreSqlTablePrivileges privileges,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    ) => _methods.GrantAsync(_db, schemaName, tableName, role, privileges, tx, cancellationToken);

    /// <summary>
    /// Checks whether a role was given permissions on a table. Permissions through another role do not count.
    /// </summary>
    /// <typeparam name="T">The type representing the table.</typeparam>
    /// <param name="role">The role, exactly as it is named, or <c>PUBLIC</c> for every role.</param>
    /// <param name="privileges">The permissions.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns><c>true</c> if the role has all of the permissions; otherwise, <c>false</c>.</returns>
    public Task<bool> DoesGrantExistAsync<T>(
        string role,
        DmPostgreSqlTablePrivileges privileges,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    ) => DoesGrantExistAsync(typeof(T), role, privileges, tx, cancellationToken);

    /// <summary>
    /// Checks whether a role was given permissions on a table. Permissions through another role do not count.
    /// </summary>
    /// <param name="type">The type representing the table.</param>
    /// <param name="role">The role, exactly as it is named, or <c>PUBLIC</c> for every role.</param>
    /// <param name="privileges">The permissions.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns><c>true</c> if the role has all of the permissions; otherwise, <c>false</c>.</returns>
    public Task<bool> DoesGrantExistAsync(
        Type type,
        string role,
        DmPostgreSqlTablePrivileges privileges,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        var (schemaName, tableName) = DmTableFactory.GetTableName(type);
        return DoesGrantExistAsync(schemaName, tableName, role, privileges, tx, cancellationToken);
    }

    /// <summary>
    /// Checks whether a role was given permissions on a table. Permissions through another role do not count.
    /// </summary>
    /// <param name="schemaName">The schema name.</param>
    /// <param name="tableName">The table name.</param>
    /// <param name="role">The role, exactly as it is named, or <c>PUBLIC</c> for every role.</param>
    /// <param name="privileges">The permissions.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns><c>true</c> if the role has all of the permissions; otherwise, <c>false</c>.</returns>
    public Task<bool> DoesGrantExistAsync(
        string? schemaName,
        string tableName,
        string role,
        DmPostgreSqlTablePrivileges privileges,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    ) => _methods.DoesGrantExistAsync(_db, schemaName, tableName, role, privileges, tx, cancellationToken);

    /// <summary>
    /// Gets the permissions of a role on a table.
    /// </summary>
    /// <typeparam name="T">The type representing the table.</typeparam>
    /// <param name="role">The role, exactly as it is named, or <c>PUBLIC</c> for every role.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The permissions, or null if the role has none.</returns>
    public Task<DmPostgreSqlGrant?> GetGrantAsync<T>(
        string role,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    ) => GetGrantAsync(typeof(T), role, tx, cancellationToken);

    /// <summary>
    /// Gets the permissions of a role on a table.
    /// </summary>
    /// <param name="type">The type representing the table.</param>
    /// <param name="role">The role, exactly as it is named, or <c>PUBLIC</c> for every role.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The permissions, or null if the role has none.</returns>
    public Task<DmPostgreSqlGrant?> GetGrantAsync(
        Type type,
        string role,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        var (schemaName, tableName) = DmTableFactory.GetTableName(type);
        return GetGrantAsync(schemaName, tableName, role, tx, cancellationToken);
    }

    /// <summary>
    /// Gets the permissions of a role on a table.
    /// </summary>
    /// <param name="schemaName">The schema name.</param>
    /// <param name="tableName">The table name.</param>
    /// <param name="role">The role, exactly as it is named, or <c>PUBLIC</c> for every role.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The permissions, or null if the role has none.</returns>
    public Task<DmPostgreSqlGrant?> GetGrantAsync(
        string? schemaName,
        string tableName,
        string role,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    ) => _methods.GetGrantAsync(_db, schemaName, tableName, role, tx, cancellationToken);

    /// <summary>
    /// Gets the permissions on a table.
    /// </summary>
    /// <typeparam name="T">The type representing the table.</typeparam>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The permissions of each role that has any, the owner included.</returns>
    public Task<List<DmPostgreSqlGrant>> GetGrantsAsync<T>(
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    ) => GetGrantsAsync(typeof(T), tx, cancellationToken);

    /// <summary>
    /// Gets the permissions on a table.
    /// </summary>
    /// <param name="type">The type representing the table.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The permissions of each role that has any, the owner included.</returns>
    public Task<List<DmPostgreSqlGrant>> GetGrantsAsync(
        Type type,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        var (schemaName, tableName) = DmTableFactory.GetTableName(type);
        return GetGrantsAsync(schemaName, tableName, tx, cancellationToken);
    }

    /// <summary>
    /// Gets the permissions on a table.
    /// </summary>
    /// <param name="schemaName">The schema name.</param>
    /// <param name="tableName">The table name.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The permissions of each role that has any, the owner included.</returns>
    public Task<List<DmPostgreSqlGrant>> GetGrantsAsync(
        string? schemaName,
        string tableName,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    ) => _methods.GetGrantsAsync(_db, schemaName, tableName, tx, cancellationToken);

    /// <summary>
    /// Takes permissions on a table away from a role. Its use of the schema and the sequences stays.
    /// </summary>
    /// <typeparam name="T">The type representing the table.</typeparam>
    /// <param name="role">The role, exactly as it is named, or <c>PUBLIC</c> for every role.</param>
    /// <param name="privileges">The permissions.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns><c>true</c> if the role had any of them; otherwise, <c>false</c>.</returns>
    public Task<bool> RevokeAsync<T>(
        string role,
        DmPostgreSqlTablePrivileges privileges,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    ) => RevokeAsync(typeof(T), role, privileges, tx, cancellationToken);

    /// <summary>
    /// Takes permissions on a table away from a role. Its use of the schema and the sequences stays.
    /// </summary>
    /// <param name="type">The type representing the table.</param>
    /// <param name="role">The role, exactly as it is named, or <c>PUBLIC</c> for every role.</param>
    /// <param name="privileges">The permissions.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns><c>true</c> if the role had any of them; otherwise, <c>false</c>.</returns>
    public Task<bool> RevokeAsync(
        Type type,
        string role,
        DmPostgreSqlTablePrivileges privileges,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        var (schemaName, tableName) = DmTableFactory.GetTableName(type);
        return RevokeAsync(schemaName, tableName, role, privileges, tx, cancellationToken);
    }

    /// <summary>
    /// Takes permissions on a table away from a role. Its use of the schema and the sequences stays.
    /// </summary>
    /// <param name="schemaName">The schema name.</param>
    /// <param name="tableName">The table name.</param>
    /// <param name="role">The role, exactly as it is named, or <c>PUBLIC</c> for every role.</param>
    /// <param name="privileges">The permissions.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns><c>true</c> if the role had any of them; otherwise, <c>false</c>.</returns>
    public Task<bool> RevokeAsync(
        string? schemaName,
        string tableName,
        string role,
        DmPostgreSqlTablePrivileges privileges,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    ) => _methods.RevokeAsync(_db, schemaName, tableName, role, privileges, tx, cancellationToken);

    /// <summary>
    /// Creates a function that returns a session value set with <c>DmSession</c>, or null when it is not set. Policies compare rows with it.
    /// </summary>
    /// <param name="schemaName">The schema of the function.</param>
    /// <param name="functionName">The name of the function.</param>
    /// <param name="sessionValueName">The name of the session value, such as <c>app.organization_id</c>.</param>
    /// <param name="valueType">The type of the value, such as <c>typeof(Guid)</c>. An array type is for a list of values.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns><c>true</c> if the function was created; otherwise, <c>false</c>.</returns>
    public Task<bool> CreateSessionValueFunctionIfNotExistsAsync(
        string? schemaName,
        string functionName,
        string sessionValueName,
        Type valueType,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    ) => _methods.CreateSessionValueFunctionIfNotExistsAsync(_db, schemaName, functionName, sessionValueName, valueType, tx, cancellationToken);

    /// <summary>
    /// Creates a function that returns a session value.
    /// </summary>
    /// <param name="function">The function.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns><c>true</c> if the function was created; otherwise, <c>false</c>.</returns>
    public Task<bool> CreateSessionValueFunctionIfNotExistsAsync(
        DmPostgreSqlSessionValueFunction function,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    ) => _methods.CreateSessionValueFunctionIfNotExistsAsync(_db, function, tx, cancellationToken);

    /// <summary>
    /// Checks whether a function that returns a session value exists.
    /// </summary>
    /// <param name="schemaName">The schema of the function.</param>
    /// <param name="functionName">The name of the function.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns><c>true</c> if the function exists; otherwise, <c>false</c>.</returns>
    public Task<bool> DoesSessionValueFunctionExistAsync(
        string? schemaName,
        string functionName,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    ) => _methods.DoesSessionValueFunctionExistAsync(_db, schemaName, functionName, tx, cancellationToken);

    /// <summary>
    /// Gets a function that returns a session value.
    /// </summary>
    /// <param name="schemaName">The schema of the function.</param>
    /// <param name="functionName">The name of the function.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The function, or null if it does not exist.</returns>
    public Task<DmPostgreSqlSessionValueFunction?> GetSessionValueFunctionAsync(
        string? schemaName,
        string functionName,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    ) => _methods.GetSessionValueFunctionAsync(_db, schemaName, functionName, tx, cancellationToken);

    /// <summary>
    /// Gets the functions of a schema that return a session value.
    /// </summary>
    /// <param name="schemaName">The schema.</param>
    /// <param name="functionNameFilter">An optional filter, where <c>*</c> matches any text.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The functions.</returns>
    public Task<List<DmPostgreSqlSessionValueFunction>> GetSessionValueFunctionsAsync(
        string? schemaName,
        string? functionNameFilter = null,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    ) => _methods.GetSessionValueFunctionsAsync(_db, schemaName, functionNameFilter, tx, cancellationToken);

    /// <summary>
    /// Gets the names of the functions of a schema that return a session value.
    /// </summary>
    /// <param name="schemaName">The schema.</param>
    /// <param name="functionNameFilter">An optional filter, where <c>*</c> matches any text.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The names.</returns>
    public Task<List<string>> GetSessionValueFunctionNamesAsync(
        string? schemaName,
        string? functionNameFilter = null,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    ) => _methods.GetSessionValueFunctionNamesAsync(_db, schemaName, functionNameFilter, tx, cancellationToken);

    /// <summary>
    /// Renames a function that returns a session value. Policies that use it follow the new name.
    /// </summary>
    /// <param name="schemaName">The schema of the function.</param>
    /// <param name="functionName">The name of the function.</param>
    /// <param name="newFunctionName">The new name.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns><c>true</c> if the function was renamed; otherwise, <c>false</c>.</returns>
    public Task<bool> RenameSessionValueFunctionIfExistsAsync(
        string? schemaName,
        string functionName,
        string newFunctionName,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    ) => _methods.RenameSessionValueFunctionIfExistsAsync(_db, schemaName, functionName, newFunctionName, tx, cancellationToken);

    /// <summary>
    /// Drops a function that returns a session value. PostgreSQL refuses while a policy uses it.
    /// </summary>
    /// <param name="schemaName">The schema of the function.</param>
    /// <param name="functionName">The name of the function.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns><c>true</c> if the function was dropped; otherwise, <c>false</c>.</returns>
    public Task<bool> DropSessionValueFunctionIfExistsAsync(
        string? schemaName,
        string functionName,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    ) => _methods.DropSessionValueFunctionIfExistsAsync(_db, schemaName, functionName, tx, cancellationToken);

    /// <summary>
    /// Checks whether a view reads its tables with the permissions and policies of the role that queries it.
    /// </summary>
    /// <param name="schemaName">The schema of the view.</param>
    /// <param name="viewName">The name of the view.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns><c>true</c> if it does; <c>false</c> if it uses those of its owner, or does not exist.</returns>
    public Task<bool> IsSecurityInvokerViewAsync(
        string? schemaName,
        string viewName,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    ) => _methods.IsSecurityInvokerViewAsync(_db, schemaName, viewName, tx, cancellationToken);

    /// <summary>
    /// Makes a view read its tables with the permissions and policies of the role that queries it, or with those of its owner. This needs PostgreSQL 15 or later.
    /// </summary>
    /// <param name="schemaName">The schema of the view.</param>
    /// <param name="viewName">The name of the view.</param>
    /// <param name="isSecurityInvoker">Whether to use those of the role that queries it.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns><c>true</c> if the view exists; otherwise, <c>false</c>.</returns>
    public Task<bool> SetSecurityInvokerIfViewExistsAsync(
        string? schemaName,
        string viewName,
        bool isSecurityInvoker,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    ) => _methods.SetSecurityInvokerIfViewExistsAsync(_db, schemaName, viewName, isSecurityInvoker, tx, cancellationToken);

    /// <summary>
    /// Takes every permission in a schema, and on the schema itself, away from a role. A role that has permissions cannot be dropped.
    /// </summary>
    /// <param name="schemaName">The schema.</param>
    /// <param name="role">The role, exactly as it is named, or <c>PUBLIC</c> for every role.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns><c>true</c> if the schema and the role exist; otherwise, <c>false</c>.</returns>
    public Task<bool> RevokeAllInSchemaAsync(
        string? schemaName,
        string role,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    ) => _methods.RevokeAllInSchemaAsync(_db, schemaName, role, tx, cancellationToken);

    /// <summary>
    /// Checks whether the server has a role.
    /// </summary>
    /// <param name="roleName">The name of the role. Uppercase and lowercase letters are different.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns><c>true</c> if the role exists; otherwise, <c>false</c>.</returns>
    public Task<bool> DoesRoleExistAsync(
        string roleName,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    ) => _methods.DoesRoleExistAsync(_db, roleName, tx, cancellationToken);

    /// <summary>
    /// Gets a role.
    /// </summary>
    /// <param name="roleName">The name of the role. Uppercase and lowercase letters are different.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The role, or null if it does not exist.</returns>
    public Task<DmPostgreSqlRole?> GetRoleAsync(
        string roleName,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    ) => _methods.GetRoleAsync(_db, roleName, tx, cancellationToken);

    /// <summary>
    /// Gets the roles of the server, without those that PostgreSQL has itself.
    /// </summary>
    /// <param name="roleNameFilter">An optional filter, where <c>*</c> matches any text.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The roles.</returns>
    public Task<List<DmPostgreSqlRole>> GetRolesAsync(
        string? roleNameFilter = null,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    ) => _methods.GetRolesAsync(_db, roleNameFilter, tx, cancellationToken);

    /// <summary>
    /// Gets the names of the roles of the server, without those that PostgreSQL has itself.
    /// </summary>
    /// <param name="roleNameFilter">An optional filter, where <c>*</c> matches any text.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The names.</returns>
    public Task<List<string>> GetRoleNamesAsync(
        string? roleNameFilter = null,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    ) => _methods.GetRoleNamesAsync(_db, roleNameFilter, tx, cancellationToken);

    /// <summary>
    /// Creates a role.
    /// </summary>
    /// <param name="role">The role.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns><c>true</c> if the role was created; otherwise, <c>false</c>.</returns>
    public Task<bool> CreateRoleIfNotExistsAsync(
        DmPostgreSqlRole role,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    ) => _methods.CreateRoleIfNotExistsAsync(_db, role, tx, cancellationToken);

    /// <summary>
    /// Creates a role.
    /// </summary>
    /// <param name="roleName">The name of the role. Uppercase and lowercase letters are different.</param>
    /// <param name="canLogin">Whether the role can connect to the server.</param>
    /// <param name="password">The password. Only its hash is sent to the server.</param>
    /// <param name="bypassesRowSecurity">Whether no policy applies to the role.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns><c>true</c> if the role was created; otherwise, <c>false</c>.</returns>
    public Task<bool> CreateRoleIfNotExistsAsync(
        string roleName,
        bool canLogin = false,
        string? password = null,
        bool bypassesRowSecurity = false,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    ) => _methods.CreateRoleIfNotExistsAsync(_db, roleName, canLogin, password, bypassesRowSecurity, tx, cancellationToken);

    /// <summary>
    /// Changes the role with the same name. Without a password, the role keeps the one it has.
    /// </summary>
    /// <param name="role">The role as it should be.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns><c>true</c> if the role exists; otherwise, <c>false</c>.</returns>
    public Task<bool> AlterRoleIfExistsAsync(
        DmPostgreSqlRole role,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    ) => _methods.AlterRoleIfExistsAsync(_db, role, tx, cancellationToken);

    /// <summary>
    /// Renames a role. Its permissions and policies follow the new name.
    /// </summary>
    /// <param name="roleName">The name of the role. Uppercase and lowercase letters are different.</param>
    /// <param name="newRoleName">The new name.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns><c>true</c> if the role was renamed; otherwise, <c>false</c>.</returns>
    public Task<bool> RenameRoleIfExistsAsync(
        string roleName,
        string newRoleName,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    ) => _methods.RenameRoleIfExistsAsync(_db, roleName, newRoleName, tx, cancellationToken);

    /// <summary>
    /// Drops a role. PostgreSQL refuses while the role owns anything, has permissions or is in a policy.
    /// </summary>
    /// <param name="roleName">The name of the role. Uppercase and lowercase letters are different.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns><c>true</c> if the role was dropped; otherwise, <c>false</c>.</returns>
    public Task<bool> DropRoleIfExistsAsync(
        string roleName,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    ) => _methods.DropRoleIfExistsAsync(_db, roleName, tx, cancellationToken);

    /// <summary>
    /// Creates a view that reads its tables with the permissions and policies of the role that queries it, and not those of its owner. This needs PostgreSQL 15 or later.
    /// </summary>
    /// <param name="schemaName">The schema of the view.</param>
    /// <param name="viewName">The name of the view.</param>
    /// <param name="definition">The query of the view.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns><c>true</c> if the view was created; otherwise, <c>false</c>.</returns>
    public Task<bool> CreateSecurityInvokerViewIfNotExistsAsync(
        string? schemaName,
        string viewName,
        string definition,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    ) => _methods.CreateSecurityInvokerViewIfNotExistsAsync(_db, schemaName, viewName, definition, tx, cancellationToken);

    /// <summary>
    /// Checks whether a role is a member of a role. Membership through another role does not count.
    /// </summary>
    /// <param name="roleName">The name of the role.</param>
    /// <param name="memberName">The name of the member.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns><c>true</c> if it is a member; otherwise, <c>false</c>.</returns>
    public Task<bool> DoesRoleMemberExistAsync(
        string roleName,
        string memberName,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    ) => _methods.DoesRoleMemberExistAsync(_db, roleName, memberName, tx, cancellationToken);

    /// <summary>
    /// Gets the names of the members of a role.
    /// </summary>
    /// <param name="roleName">The name of the role.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The names.</returns>
    public Task<List<string>> GetRoleMemberNamesAsync(
        string roleName,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    ) => _methods.GetRoleMemberNamesAsync(_db, roleName, tx, cancellationToken);

    /// <summary>
    /// Makes a role a member of a role, which gives it the permissions of the role.
    /// </summary>
    /// <param name="roleName">The name of the role.</param>
    /// <param name="memberName">The name of the member.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns><c>true</c> if the member was added; otherwise, <c>false</c>.</returns>
    public Task<bool> AddRoleMemberIfNotExistsAsync(
        string roleName,
        string memberName,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    ) => _methods.AddRoleMemberIfNotExistsAsync(_db, roleName, memberName, tx, cancellationToken);

    /// <summary>
    /// Removes a member from a role.
    /// </summary>
    /// <param name="roleName">The name of the role.</param>
    /// <param name="memberName">The name of the member.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns><c>true</c> if the member was removed; otherwise, <c>false</c>.</returns>
    public Task<bool> RemoveRoleMemberIfExistsAsync(
        string roleName,
        string memberName,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    ) => _methods.RemoveRoleMemberIfExistsAsync(_db, roleName, memberName, tx, cancellationToken);

    /// <summary>
    /// Checks whether an enum type exists.
    /// </summary>
    /// <param name="schemaName">The schema name.</param>
    /// <param name="enumName">The name of the enum type.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns><c>true</c> if the enum type exists; otherwise, <c>false</c>.</returns>
    public Task<bool> DoesEnumExistAsync(
        string? schemaName,
        string enumName,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    ) => _methods.DoesEnumExistAsync(_db, schemaName, enumName, tx, cancellationToken);

    /// <summary>
    /// Gets the names of the enum types.
    /// </summary>
    /// <param name="schemaName">The schema name.</param>
    /// <param name="enumNameFilter">An optional filter, where <c>*</c> matches any text.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The names, as they are stored.</returns>
    public Task<List<string>> GetEnumNamesAsync(
        string? schemaName,
        string? enumNameFilter = null,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    ) => _methods.GetEnumNamesAsync(_db, schemaName, enumNameFilter, tx, cancellationToken);

    /// <summary>
    /// Gets the enum types.
    /// </summary>
    /// <param name="schemaName">The schema name.</param>
    /// <param name="enumNameFilter">An optional filter, where <c>*</c> matches any text.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The enum types.</returns>
    public Task<List<DmPostgreSqlEnum>> GetEnumsAsync(
        string? schemaName,
        string? enumNameFilter = null,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    ) => _methods.GetEnumsAsync(_db, schemaName, enumNameFilter, tx, cancellationToken);

    /// <summary>
    /// Gets an enum type.
    /// </summary>
    /// <param name="schemaName">The schema name.</param>
    /// <param name="enumName">The name of the enum type.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The enum type, or null if it does not exist.</returns>
    public Task<DmPostgreSqlEnum?> GetEnumAsync(
        string? schemaName,
        string enumName,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    ) => _methods.GetEnumAsync(_db, schemaName, enumName, tx, cancellationToken);

    /// <summary>
    /// Creates an enum type, with the casts that Dapper needs to write its values.
    /// </summary>
    /// <param name="enumeration">The enum type.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns><c>true</c> if the enum type was created; otherwise, <c>false</c>.</returns>
    public Task<bool> CreateEnumIfNotExistsAsync(
        DmPostgreSqlEnum enumeration,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    ) => _methods.CreateEnumIfNotExistsAsync(_db, enumeration, tx, cancellationToken);

    /// <summary>
    /// Creates an enum type, with the casts that Dapper needs to write its values.
    /// </summary>
    /// <param name="schemaName">The schema name.</param>
    /// <param name="enumName">The name of the enum type.</param>
    /// <param name="labels">The values, in the order in which PostgreSQL sorts them.</param>
    /// <param name="hasCasts">Whether to create the casts that Dapper needs to write the values.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns><c>true</c> if the enum type was created; otherwise, <c>false</c>.</returns>
    public Task<bool> CreateEnumIfNotExistsAsync(
        string? schemaName,
        string enumName,
        IEnumerable<string> labels,
        bool hasCasts = true,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    ) => _methods.CreateEnumIfNotExistsAsync(_db, schemaName, enumName, labels, hasCasts, tx, cancellationToken);

    /// <summary>
    /// Changes an enum type to match the one you give: adds and renames values, and creates the casts. PostgreSQL cannot remove a value, so that throws. A new value cannot be used in the same transaction.
    /// </summary>
    /// <param name="enumeration">The enum type as it should be.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns><c>true</c> if the enum type exists; otherwise, <c>false</c>.</returns>
    public Task<bool> AlterEnumIfExistsAsync(
        DmPostgreSqlEnum enumeration,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    ) => _methods.AlterEnumIfExistsAsync(_db, enumeration, tx, cancellationToken);

    /// <summary>
    /// Renames an enum type. The columns that use it keep it.
    /// </summary>
    /// <param name="schemaName">The schema name.</param>
    /// <param name="enumName">The name of the enum type.</param>
    /// <param name="newEnumName">The new name.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns><c>true</c> if the enum type was renamed; otherwise, <c>false</c>.</returns>
    public Task<bool> RenameEnumIfExistsAsync(
        string? schemaName,
        string enumName,
        string newEnumName,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    ) => _methods.RenameEnumIfExistsAsync(_db, schemaName, enumName, newEnumName, tx, cancellationToken);

    /// <summary>
    /// Drops an enum type and its casts. PostgreSQL refuses while a column uses it.
    /// </summary>
    /// <param name="schemaName">The schema name.</param>
    /// <param name="enumName">The name of the enum type.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns><c>true</c> if the enum type was dropped; otherwise, <c>false</c>.</returns>
    public Task<bool> DropEnumIfExistsAsync(
        string? schemaName,
        string enumName,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    ) => _methods.DropEnumIfExistsAsync(_db, schemaName, enumName, tx, cancellationToken);

    /// <summary>
    /// Checks whether a domain exists.
    /// </summary>
    /// <param name="schemaName">The schema name.</param>
    /// <param name="domainName">The name of the domain.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns><c>true</c> if the domain exists; otherwise, <c>false</c>.</returns>
    public Task<bool> DoesDomainExistAsync(
        string? schemaName,
        string domainName,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    ) => _methods.DoesDomainExistAsync(_db, schemaName, domainName, tx, cancellationToken);

    /// <summary>
    /// Gets the names of the domains.
    /// </summary>
    /// <param name="schemaName">The schema name.</param>
    /// <param name="domainNameFilter">An optional filter, where <c>*</c> matches any text.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The names, as they are stored.</returns>
    public Task<List<string>> GetDomainNamesAsync(
        string? schemaName,
        string? domainNameFilter = null,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    ) => _methods.GetDomainNamesAsync(_db, schemaName, domainNameFilter, tx, cancellationToken);

    /// <summary>
    /// Gets the domains.
    /// </summary>
    /// <param name="schemaName">The schema name.</param>
    /// <param name="domainNameFilter">An optional filter, where <c>*</c> matches any text.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The domains.</returns>
    public Task<List<DmPostgreSqlDomain>> GetDomainsAsync(
        string? schemaName,
        string? domainNameFilter = null,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    ) => _methods.GetDomainsAsync(_db, schemaName, domainNameFilter, tx, cancellationToken);

    /// <summary>
    /// Gets a domain.
    /// </summary>
    /// <param name="schemaName">The schema name.</param>
    /// <param name="domainName">The name of the domain.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The domain, or null if it does not exist.</returns>
    public Task<DmPostgreSqlDomain?> GetDomainAsync(
        string? schemaName,
        string domainName,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    ) => _methods.GetDomainAsync(_db, schemaName, domainName, tx, cancellationToken);

    /// <summary>
    /// Creates a domain.
    /// </summary>
    /// <param name="domain">The domain.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns><c>true</c> if the domain was created; otherwise, <c>false</c>.</returns>
    public Task<bool> CreateDomainIfNotExistsAsync(
        DmPostgreSqlDomain domain,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    ) => _methods.CreateDomainIfNotExistsAsync(_db, domain, tx, cancellationToken);

    /// <summary>
    /// Creates a domain.
    /// </summary>
    /// <param name="schemaName">The schema name.</param>
    /// <param name="domainName">The name of the domain.</param>
    /// <param name="dataType">The type that it is based on, such as <c>varchar(80)</c>.</param>
    /// <param name="check">The condition for the values, which it calls <c>VALUE</c>.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns><c>true</c> if the domain was created; otherwise, <c>false</c>.</returns>
    public Task<bool> CreateDomainIfNotExistsAsync(
        string? schemaName,
        string domainName,
        string dataType,
        string? check = null,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    ) => _methods.CreateDomainIfNotExistsAsync(_db, schemaName, domainName, dataType, check, tx, cancellationToken);

    /// <summary>
    /// Changes the check, the default and NOT NULL of a domain to match the one you give. PostgreSQL refuses when rows break the check. It cannot change the type, so that throws.
    /// </summary>
    /// <param name="domain">The domain as it should be.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns><c>true</c> if the domain exists; otherwise, <c>false</c>.</returns>
    public Task<bool> AlterDomainIfExistsAsync(
        DmPostgreSqlDomain domain,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    ) => _methods.AlterDomainIfExistsAsync(_db, domain, tx, cancellationToken);

    /// <summary>
    /// Renames a domain. The columns that use it keep it.
    /// </summary>
    /// <param name="schemaName">The schema name.</param>
    /// <param name="domainName">The name of the domain.</param>
    /// <param name="newDomainName">The new name.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns><c>true</c> if the domain was renamed; otherwise, <c>false</c>.</returns>
    public Task<bool> RenameDomainIfExistsAsync(
        string? schemaName,
        string domainName,
        string newDomainName,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    ) => _methods.RenameDomainIfExistsAsync(_db, schemaName, domainName, newDomainName, tx, cancellationToken);

    /// <summary>
    /// Drops a domain. PostgreSQL refuses while a column uses it.
    /// </summary>
    /// <param name="schemaName">The schema name.</param>
    /// <param name="domainName">The name of the domain.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns><c>true</c> if the domain was dropped; otherwise, <c>false</c>.</returns>
    public Task<bool> DropDomainIfExistsAsync(
        string? schemaName,
        string domainName,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    ) => _methods.DropDomainIfExistsAsync(_db, schemaName, domainName, tx, cancellationToken);

    /// <summary>
    /// Checks whether an extension exists.
    /// </summary>
    /// <param name="extensionName">The name of the extension.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns><c>true</c> if the extension exists; otherwise, <c>false</c>.</returns>
    public Task<bool> DoesExtensionExistAsync(
        string extensionName,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    ) => _methods.DoesExtensionExistAsync(_db, extensionName, tx, cancellationToken);

    /// <summary>
    /// Gets the names of the extensions.
    /// </summary>
    /// <param name="extensionNameFilter">An optional filter, where <c>*</c> matches any text.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The names, as they are stored.</returns>
    public Task<List<string>> GetExtensionNamesAsync(
        string? extensionNameFilter = null,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    ) => _methods.GetExtensionNamesAsync(_db, extensionNameFilter, tx, cancellationToken);

    /// <summary>
    /// Gets the installed extensions.
    /// </summary>
    /// <param name="extensionNameFilter">An optional filter, where <c>*</c> matches any text.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The extensions.</returns>
    public Task<List<DmPostgreSqlExtension>> GetExtensionsAsync(
        string? extensionNameFilter = null,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    ) => _methods.GetExtensionsAsync(_db, extensionNameFilter, tx, cancellationToken);

    /// <summary>
    /// Gets an extension.
    /// </summary>
    /// <param name="extensionName">The name of the extension.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The extension, or null if it does not exist.</returns>
    public Task<DmPostgreSqlExtension?> GetExtensionAsync(
        string extensionName,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    ) => _methods.GetExtensionAsync(_db, extensionName, tx, cancellationToken);

    /// <summary>
    /// Creates an extension, and the extensions that it needs.
    /// </summary>
    /// <param name="extension">The extension.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns><c>true</c> if the extension was created; otherwise, <c>false</c>.</returns>
    public Task<bool> CreateExtensionIfNotExistsAsync(
        DmPostgreSqlExtension extension,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    ) => _methods.CreateExtensionIfNotExistsAsync(_db, extension, tx, cancellationToken);

    /// <summary>
    /// Creates an extension, and the extensions that it needs.
    /// </summary>
    /// <param name="extensionName">The name of the extension.</param>
    /// <param name="schemaName">The schema for its types and functions. Null is the default schema.</param>
    /// <param name="version">The version. Null is the one that PostgreSQL chooses.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns><c>true</c> if the extension was created; otherwise, <c>false</c>.</returns>
    public Task<bool> CreateExtensionIfNotExistsAsync(
        string extensionName,
        string? schemaName = null,
        string? version = null,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    ) => _methods.CreateExtensionIfNotExistsAsync(_db, extensionName, schemaName, version, tx, cancellationToken);

    /// <summary>
    /// Moves an extension to another schema, or updates it to another version. What is null stays as it is.
    /// </summary>
    /// <param name="extension">The extension as it should be.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns><c>true</c> if the extension exists; otherwise, <c>false</c>.</returns>
    public Task<bool> AlterExtensionIfExistsAsync(
        DmPostgreSqlExtension extension,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    ) => _methods.AlterExtensionIfExistsAsync(_db, extension, tx, cancellationToken);

    /// <summary>
    /// Drops an extension. PostgreSQL refuses while something uses it.
    /// </summary>
    /// <param name="extensionName">The name of the extension.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns><c>true</c> if the extension was dropped; otherwise, <c>false</c>.</returns>
    public Task<bool> DropExtensionIfExistsAsync(
        string extensionName,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    ) => _methods.DropExtensionIfExistsAsync(_db, extensionName, tx, cancellationToken);

    /// <summary>
    /// Creates the enum type of a .NET enum with <c>[DmPostgreSqlEnum]</c>, with the casts that Dapper needs to write its values.
    /// </summary>
    /// <typeparam name="TEnum">The .NET enum.</typeparam>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns><c>true</c> if the enum type was created; otherwise, <c>false</c>.</returns>
    public Task<bool> CreateEnumIfNotExistsAsync<TEnum>(
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
        where TEnum : struct, Enum =>
        _methods.CreateEnumIfNotExistsAsync(_db, DmPostgreSqlEnum.FromType<TEnum>(), tx, cancellationToken);

    /// <summary>
    /// Changes the enum type of a .NET enum with <c>[DmPostgreSqlEnum]</c> to match it: adds and renames values, and creates the
    /// casts. PostgreSQL cannot remove a value, so that throws.
    /// </summary>
    /// <typeparam name="TEnum">The .NET enum.</typeparam>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns><c>true</c> if the enum type exists; otherwise, <c>false</c>.</returns>
    public Task<bool> AlterEnumIfExistsAsync<TEnum>(
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
        where TEnum : struct, Enum =>
        _methods.AlterEnumIfExistsAsync(_db, DmPostgreSqlEnum.FromType<TEnum>(), tx, cancellationToken);

    /// <summary>
    /// Creates a trigger if it does not exist.
    /// </summary>
    /// <typeparam name="T">The type representing the table.</typeparam>
    /// <param name="triggerName">The name of the trigger.</param>
    /// <param name="timing">When the trigger runs.</param>
    /// <param name="events">What the trigger runs for.</param>
    /// <param name="body">The body, in PL/pgSQL. In a trigger that runs before the change, it returns <c>NEW</c>, or <c>NULL</c> to skip the row.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns><c>true</c> if the trigger was created; otherwise, <c>false</c>.</returns>
    public Task<bool> CreateTriggerIfNotExistsAsync<T>(
        string triggerName,
        DmPostgreSqlTriggerTiming timing,
        DmPostgreSqlTriggerEvents events,
        string body,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    ) => CreateTriggerIfNotExistsAsync(typeof(T), triggerName, timing, events, body, tx, cancellationToken);

    /// <summary>
    /// Creates a trigger if it does not exist.
    /// </summary>
    /// <param name="type">The type representing the table.</param>
    /// <param name="triggerName">The name of the trigger.</param>
    /// <param name="timing">When the trigger runs.</param>
    /// <param name="events">What the trigger runs for.</param>
    /// <param name="body">The body, in PL/pgSQL. In a trigger that runs before the change, it returns <c>NEW</c>, or <c>NULL</c> to skip the row.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns><c>true</c> if the trigger was created; otherwise, <c>false</c>.</returns>
    public Task<bool> CreateTriggerIfNotExistsAsync(
        Type type,
        string triggerName,
        DmPostgreSqlTriggerTiming timing,
        DmPostgreSqlTriggerEvents events,
        string body,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        var (schemaName, tableName) = DmTableFactory.GetTableName(type);
        return CreateTriggerIfNotExistsAsync(schemaName, tableName, triggerName, timing, events, body, tx, cancellationToken);
    }

    /// <summary>
    /// Creates a trigger if it does not exist.
    /// </summary>
    /// <param name="schemaName">The schema name.</param>
    /// <param name="tableName">The table name.</param>
    /// <param name="triggerName">The name of the trigger.</param>
    /// <param name="timing">When the trigger runs.</param>
    /// <param name="events">What the trigger runs for.</param>
    /// <param name="body">The body, in PL/pgSQL. In a trigger that runs before the change, it returns <c>NEW</c>, or <c>NULL</c> to skip the row.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns><c>true</c> if the trigger was created; otherwise, <c>false</c>.</returns>
    public Task<bool> CreateTriggerIfNotExistsAsync(
        string? schemaName,
        string tableName,
        string triggerName,
        DmPostgreSqlTriggerTiming timing,
        DmPostgreSqlTriggerEvents events,
        string body,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    ) =>
        CreateTriggerIfNotExistsAsync(
            schemaName,
            tableName,
            new DmPostgreSqlTrigger(triggerName, timing, events, body),
            tx,
            cancellationToken
        );

    /// <summary>
    /// Creates a function if it does not exist.
    /// </summary>
    /// <param name="schemaName">The schema of the function, or null for the default schema.</param>
    /// <param name="functionName">The name of the function.</param>
    /// <param name="returns">The type of the result, such as <c>integer</c>, <c>SETOF app.users</c> or <c>TABLE(id integer)</c>.</param>
    /// <param name="body">The body, without the quotes around it.</param>
    /// <param name="parameters">The parameters as SQL, without the parentheses around them.</param>
    /// <param name="language">The language of the body: <c>sql</c>, <c>plpgsql</c>, or another one that is installed.</param>
    /// <param name="volatility">What the function promises about its result.</param>
    /// <param name="isStrict">Whether the result is null as soon as one argument is null, without running the function.</param>
    /// <param name="isSecurityDefiner">Whether the function runs with the permissions of its owner. Give it a <paramref name="searchPath"/> too.</param>
    /// <param name="parallel">Whether PostgreSQL can use the function in a parallel query.</param>
    /// <param name="searchPath">The schemas in which the function finds tables, separated by commas, such as <c>app, pg_temp</c>.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns><c>true</c> if the function was created; otherwise, <c>false</c>.</returns>
    public Task<bool> CreateFunctionIfNotExistsAsync(
        string? schemaName,
        string functionName,
        string returns,
        string body,
        string? parameters = null,
        string language = "sql",
        DmPostgreSqlFunctionVolatility volatility = DmPostgreSqlFunctionVolatility.Volatile,
        bool isStrict = false,
        bool isSecurityDefiner = false,
        DmPostgreSqlFunctionParallel parallel = DmPostgreSqlFunctionParallel.Unsafe,
        string? searchPath = null,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    ) =>
        CreateFunctionIfNotExistsAsync(
            new DmPostgreSqlFunction(
                schemaName,
                functionName,
                returns,
                body,
                parameters,
                language,
                volatility,
                isStrict,
                isSecurityDefiner,
                parallel,
                searchPath
            ),
            tx,
            cancellationToken
        );

    /// <summary>
    /// Checks whether a materialized view exists.
    /// </summary>
    /// <param name="schemaName">The schema of the view, or null for the default schema.</param>
    /// <param name="viewName">The name of the view.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns><c>true</c> if it exists; otherwise, <c>false</c>.</returns>
    public Task<bool> DoesMaterializedViewExistAsync(
        string? schemaName,
        string viewName,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    ) =>
        _methods.DoesMaterializedViewExistAsync(_db, schemaName, viewName, tx, cancellationToken);

    /// <summary>
    /// Creates a materialized view and its indexes, if the view does not exist.
    /// </summary>
    /// <param name="view">The view.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns><c>true</c> if the view was created; otherwise, <c>false</c>.</returns>
    public Task<bool> CreateMaterializedViewIfNotExistsAsync(
        DmPostgreSqlMaterializedView view,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    ) =>
        _methods.CreateMaterializedViewIfNotExistsAsync(_db, view, tx, cancellationToken);

    /// <summary>
    /// Creates a materialized view and its indexes, if the view does not exist.
    /// </summary>
    /// <param name="schemaName">The schema of the view, or null for the default schema.</param>
    /// <param name="viewName">The name of the view.</param>
    /// <param name="definition">The query. <c>{schema}</c> stands for the schema of the view.</param>
    /// <param name="indexes">The indexes. A refresh with <c>CONCURRENTLY</c> needs a unique one.</param>
    /// <param name="isPopulated">Whether the view gets its rows now. Without them, it cannot be queried before a refresh.</param>
    /// <param name="options">The storage options, such as <c>fillfactor=70</c>.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns><c>true</c> if the view was created; otherwise, <c>false</c>.</returns>
    public Task<bool> CreateMaterializedViewIfNotExistsAsync(
        string? schemaName,
        string viewName,
        string definition,
        IEnumerable<DmIndex>? indexes = null,
        bool isPopulated = true,
        IEnumerable<string>? options = null,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    ) =>
        _methods.CreateMaterializedViewIfNotExistsAsync(_db, schemaName, viewName, definition, indexes, isPopulated, options, tx, cancellationToken);

    /// <summary>
    /// Gets a materialized view with its indexes.
    /// </summary>
    /// <param name="schemaName">The schema of the view, or null for the default schema.</param>
    /// <param name="viewName">The name of the view.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The view, or null when it does not exist.</returns>
    public Task<DmPostgreSqlMaterializedView?> GetMaterializedViewAsync(
        string? schemaName,
        string viewName,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    ) =>
        _methods.GetMaterializedViewAsync(_db, schemaName, viewName, tx, cancellationToken);

    /// <summary>
    /// Gets the names of the materialized views of a schema.
    /// </summary>
    /// <param name="schemaName">The schema, or null for the default schema.</param>
    /// <param name="viewNameFilter">A name, which can have <c>*</c> and <c>?</c>.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The names.</returns>
    public Task<List<string>> GetMaterializedViewNamesAsync(
        string? schemaName,
        string? viewNameFilter = null,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    ) =>
        _methods.GetMaterializedViewNamesAsync(_db, schemaName, viewNameFilter, tx, cancellationToken);

    /// <summary>
    /// Gets the materialized views of a schema with their indexes.
    /// </summary>
    /// <param name="schemaName">The schema, or null for the default schema.</param>
    /// <param name="viewNameFilter">A name, which can have <c>*</c> and <c>?</c>.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The views.</returns>
    public Task<List<DmPostgreSqlMaterializedView>> GetMaterializedViewsAsync(
        string? schemaName,
        string? viewNameFilter = null,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    ) =>
        _methods.GetMaterializedViewsAsync(_db, schemaName, viewNameFilter, tx, cancellationToken);

    /// <summary>
    /// Changes a materialized view. PostgreSQL cannot replace one, so it is dropped and created again, with its permissions and the indexes that the model does not have.
    /// </summary>
    /// <param name="view">The view.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns><c>true</c> if the view exists and was changed; otherwise, <c>false</c>.</returns>
    public Task<bool> UpdateMaterializedViewIfExistsAsync(
        DmPostgreSqlMaterializedView view,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    ) =>
        _methods.UpdateMaterializedViewIfExistsAsync(_db, view, tx, cancellationToken);

    /// <summary>
    /// Changes the query of a materialized view, which keeps its indexes, options and permissions.
    /// </summary>
    /// <param name="schemaName">The schema of the view, or null for the default schema.</param>
    /// <param name="viewName">The name of the view.</param>
    /// <param name="definition">The query. <c>{schema}</c> stands for the schema of the view.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns><c>true</c> if the view exists and was changed; otherwise, <c>false</c>.</returns>
    public Task<bool> UpdateMaterializedViewIfExistsAsync(
        string? schemaName,
        string viewName,
        string definition,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    ) =>
        _methods.UpdateMaterializedViewIfExistsAsync(_db, schemaName, viewName, definition, tx, cancellationToken);

    /// <summary>
    /// Runs the query of a materialized view again, and stores its result.
    /// </summary>
    /// <param name="schemaName">The schema of the view, or null for the default schema.</param>
    /// <param name="viewName">The name of the view.</param>
    /// <param name="isConcurrent">Whether others can read the view during the refresh. This needs a unique index without a condition.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns><c>true</c> if the view exists and was refreshed; otherwise, <c>false</c>.</returns>
    public Task<bool> RefreshMaterializedViewIfExistsAsync(
        string? schemaName,
        string viewName,
        bool isConcurrent = false,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    ) =>
        _methods.RefreshMaterializedViewIfExistsAsync(_db, schemaName, viewName, isConcurrent, tx, cancellationToken);

    /// <summary>
    /// Renames a materialized view. Its indexes keep their names.
    /// </summary>
    /// <param name="schemaName">The schema of the view, or null for the default schema.</param>
    /// <param name="viewName">The name of the view.</param>
    /// <param name="newViewName">The new name.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns><c>true</c> if the view was renamed; otherwise, <c>false</c>.</returns>
    public Task<bool> RenameMaterializedViewIfExistsAsync(
        string? schemaName,
        string viewName,
        string newViewName,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    ) =>
        _methods.RenameMaterializedViewIfExistsAsync(_db, schemaName, viewName, newViewName, tx, cancellationToken);

    /// <summary>
    /// Drops a materialized view and its indexes. PostgreSQL refuses while another view uses it.
    /// </summary>
    /// <param name="schemaName">The schema of the view, or null for the default schema.</param>
    /// <param name="viewName">The name of the view.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns><c>true</c> if the view was dropped; otherwise, <c>false</c>.</returns>
    public Task<bool> DropMaterializedViewIfExistsAsync(
        string? schemaName,
        string viewName,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    ) =>
        _methods.DropMaterializedViewIfExistsAsync(_db, schemaName, viewName, tx, cancellationToken);

    /// <summary>
    /// Checks whether the materialized view of a class exists.
    /// </summary>
    /// <typeparam name="T">A class with a <see cref="DmPostgreSqlMaterializedViewAttribute"/>.</typeparam>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns><c>true</c> if it exists; otherwise, <c>false</c>.</returns>
    public Task<bool> DoesMaterializedViewExistAsync<T>(
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        var view = DmPostgreSqlMaterializedViewFactory.GetRequiredMaterializedView(typeof(T));
        return DoesMaterializedViewExistAsync(view.SchemaName, view.ViewName, tx, cancellationToken);
    }

    /// <summary>
    /// Checks whether the materialized view of a class exists.
    /// </summary>
    /// <param name="type">A class with a <see cref="DmPostgreSqlMaterializedViewAttribute"/>.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns><c>true</c> if it exists; otherwise, <c>false</c>.</returns>
    public Task<bool> DoesMaterializedViewExistAsync(
        Type type,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        var view = DmPostgreSqlMaterializedViewFactory.GetRequiredMaterializedView(type);
        return DoesMaterializedViewExistAsync(view.SchemaName, view.ViewName, tx, cancellationToken);
    }

    /// <summary>
    /// Creates the materialized view of a class and its indexes, if the view does not exist.
    /// </summary>
    /// <typeparam name="T">A class with a <see cref="DmPostgreSqlMaterializedViewAttribute"/>.</typeparam>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns><c>true</c> if the view was created; otherwise, <c>false</c>.</returns>
    public Task<bool> CreateMaterializedViewIfNotExistsAsync<T>(
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    ) =>
        CreateMaterializedViewIfNotExistsAsync(DmPostgreSqlMaterializedViewFactory.GetRequiredMaterializedView(typeof(T)), tx, cancellationToken);

    /// <summary>
    /// Creates the materialized view of a class and its indexes, if the view does not exist.
    /// </summary>
    /// <param name="type">A class with a <see cref="DmPostgreSqlMaterializedViewAttribute"/>.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns><c>true</c> if the view was created; otherwise, <c>false</c>.</returns>
    public Task<bool> CreateMaterializedViewIfNotExistsAsync(
        Type type,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    ) =>
        CreateMaterializedViewIfNotExistsAsync(DmPostgreSqlMaterializedViewFactory.GetRequiredMaterializedView(type), tx, cancellationToken);

    /// <summary>
    /// Gets the materialized view of a class with its indexes.
    /// </summary>
    /// <typeparam name="T">A class with a <see cref="DmPostgreSqlMaterializedViewAttribute"/>.</typeparam>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The view, or null when it does not exist.</returns>
    public Task<DmPostgreSqlMaterializedView?> GetMaterializedViewAsync<T>(
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        var view = DmPostgreSqlMaterializedViewFactory.GetRequiredMaterializedView(typeof(T));
        return GetMaterializedViewAsync(view.SchemaName, view.ViewName, tx, cancellationToken);
    }

    /// <summary>
    /// Gets the materialized view of a class with its indexes.
    /// </summary>
    /// <param name="type">A class with a <see cref="DmPostgreSqlMaterializedViewAttribute"/>.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The view, or null when it does not exist.</returns>
    public Task<DmPostgreSqlMaterializedView?> GetMaterializedViewAsync(
        Type type,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        var view = DmPostgreSqlMaterializedViewFactory.GetRequiredMaterializedView(type);
        return GetMaterializedViewAsync(view.SchemaName, view.ViewName, tx, cancellationToken);
    }

    /// <summary>
    /// Changes the materialized view of a class. PostgreSQL cannot replace one, so it is dropped and created again, with its permissions and the indexes that the model does not have.
    /// </summary>
    /// <typeparam name="T">A class with a <see cref="DmPostgreSqlMaterializedViewAttribute"/>.</typeparam>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns><c>true</c> if the view exists and was changed; otherwise, <c>false</c>.</returns>
    public Task<bool> UpdateMaterializedViewIfExistsAsync<T>(
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    ) =>
        UpdateMaterializedViewIfExistsAsync(DmPostgreSqlMaterializedViewFactory.GetRequiredMaterializedView(typeof(T)), tx, cancellationToken);

    /// <summary>
    /// Changes the materialized view of a class. PostgreSQL cannot replace one, so it is dropped and created again, with its permissions and the indexes that the model does not have.
    /// </summary>
    /// <param name="type">A class with a <see cref="DmPostgreSqlMaterializedViewAttribute"/>.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns><c>true</c> if the view exists and was changed; otherwise, <c>false</c>.</returns>
    public Task<bool> UpdateMaterializedViewIfExistsAsync(
        Type type,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    ) =>
        UpdateMaterializedViewIfExistsAsync(DmPostgreSqlMaterializedViewFactory.GetRequiredMaterializedView(type), tx, cancellationToken);

    /// <summary>
    /// Runs the query of the materialized view of a class again, and stores its result.
    /// </summary>
    /// <typeparam name="T">A class with a <see cref="DmPostgreSqlMaterializedViewAttribute"/>.</typeparam>
    /// <param name="isConcurrent">Whether others can read the view during the refresh. This needs a unique index without a condition.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns><c>true</c> if the view exists and was refreshed; otherwise, <c>false</c>.</returns>
    public Task<bool> RefreshMaterializedViewIfExistsAsync<T>(
        bool isConcurrent = false,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        var view = DmPostgreSqlMaterializedViewFactory.GetRequiredMaterializedView(typeof(T));
        return RefreshMaterializedViewIfExistsAsync(view.SchemaName, view.ViewName, isConcurrent, tx, cancellationToken);
    }

    /// <summary>
    /// Runs the query of the materialized view of a class again, and stores its result.
    /// </summary>
    /// <param name="type">A class with a <see cref="DmPostgreSqlMaterializedViewAttribute"/>.</param>
    /// <param name="isConcurrent">Whether others can read the view during the refresh. This needs a unique index without a condition.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns><c>true</c> if the view exists and was refreshed; otherwise, <c>false</c>.</returns>
    public Task<bool> RefreshMaterializedViewIfExistsAsync(
        Type type,
        bool isConcurrent = false,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        var view = DmPostgreSqlMaterializedViewFactory.GetRequiredMaterializedView(type);
        return RefreshMaterializedViewIfExistsAsync(view.SchemaName, view.ViewName, isConcurrent, tx, cancellationToken);
    }

    /// <summary>
    /// Renames the materialized view of a class. Its indexes keep their names.
    /// </summary>
    /// <typeparam name="T">A class with a <see cref="DmPostgreSqlMaterializedViewAttribute"/>.</typeparam>
    /// <param name="newViewName">The new name.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns><c>true</c> if the view was renamed; otherwise, <c>false</c>.</returns>
    public Task<bool> RenameMaterializedViewIfExistsAsync<T>(
        string newViewName,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        var view = DmPostgreSqlMaterializedViewFactory.GetRequiredMaterializedView(typeof(T));
        return RenameMaterializedViewIfExistsAsync(view.SchemaName, view.ViewName, newViewName, tx, cancellationToken);
    }

    /// <summary>
    /// Renames the materialized view of a class. Its indexes keep their names.
    /// </summary>
    /// <param name="type">A class with a <see cref="DmPostgreSqlMaterializedViewAttribute"/>.</param>
    /// <param name="newViewName">The new name.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns><c>true</c> if the view was renamed; otherwise, <c>false</c>.</returns>
    public Task<bool> RenameMaterializedViewIfExistsAsync(
        Type type,
        string newViewName,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        var view = DmPostgreSqlMaterializedViewFactory.GetRequiredMaterializedView(type);
        return RenameMaterializedViewIfExistsAsync(view.SchemaName, view.ViewName, newViewName, tx, cancellationToken);
    }

    /// <summary>
    /// Drops the materialized view of a class and its indexes. PostgreSQL refuses while another view uses it.
    /// </summary>
    /// <typeparam name="T">A class with a <see cref="DmPostgreSqlMaterializedViewAttribute"/>.</typeparam>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns><c>true</c> if the view was dropped; otherwise, <c>false</c>.</returns>
    public Task<bool> DropMaterializedViewIfExistsAsync<T>(
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        var view = DmPostgreSqlMaterializedViewFactory.GetRequiredMaterializedView(typeof(T));
        return DropMaterializedViewIfExistsAsync(view.SchemaName, view.ViewName, tx, cancellationToken);
    }

    /// <summary>
    /// Drops the materialized view of a class and its indexes. PostgreSQL refuses while another view uses it.
    /// </summary>
    /// <param name="type">A class with a <see cref="DmPostgreSqlMaterializedViewAttribute"/>.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns><c>true</c> if the view was dropped; otherwise, <c>false</c>.</returns>
    public Task<bool> DropMaterializedViewIfExistsAsync(
        Type type,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        var view = DmPostgreSqlMaterializedViewFactory.GetRequiredMaterializedView(type);
        return DropMaterializedViewIfExistsAsync(view.SchemaName, view.ViewName, tx, cancellationToken);
    }
}

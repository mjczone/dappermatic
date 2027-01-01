using System.Data;
using System.Runtime.CompilerServices;
using MJCZone.DapperMatic.Models;
using MJCZone.DapperMatic.Providers.Base;

namespace MJCZone.DapperMatic.Providers.MySql;

/// <summary>
/// What only MySQL can do, for one connection. Get it with <c>db.MySql()</c>.
/// </summary>
public sealed class MySqlConnectionMethods : DatabaseConnectionMethodsWithFunctions<DmMySqlTrigger, DmMySqlFunction>
{
    private readonly IDbConnection _db;
    private readonly IMySqlMethods _methods;

    /// <summary>
    /// Initializes a new instance of the <see cref="MySqlConnectionMethods"/> class.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="methods">The MySQL methods.</param>
    internal MySqlConnectionMethods(IDbConnection db, IMySqlMethods methods)
        : base(db, methods)
    {
        _db = db;
        _methods = methods;
    }

    /// <summary>
    /// Checks whether a table has a filtered view that DapperMatic created.
    /// </summary>
    /// <typeparam name="T">The type representing the table.</typeparam>
    /// <param name="viewName">The name of the view.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns><c>true</c> if the view exists; otherwise, <c>false</c>.</returns>
    public Task<bool> DoesFilteredViewExistAsync<T>(
        string viewName,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    ) => DoesFilteredViewExistAsync(typeof(T), viewName, tx, cancellationToken);

    /// <summary>
    /// Checks whether a table has a filtered view that DapperMatic created.
    /// </summary>
    /// <param name="type">The type representing the table.</param>
    /// <param name="viewName">The name of the view.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns><c>true</c> if the view exists; otherwise, <c>false</c>.</returns>
    public Task<bool> DoesFilteredViewExistAsync(
        Type type,
        string viewName,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        var (schemaName, tableName) = DmTableFactory.GetTableName(type);
        return DoesFilteredViewExistAsync(schemaName, tableName, viewName, tx, cancellationToken);
    }

    /// <summary>
    /// Checks whether a table has a filtered view that DapperMatic created.
    /// </summary>
    /// <param name="schemaName">The schema name.</param>
    /// <param name="tableName">The table name.</param>
    /// <param name="viewName">The name of the view.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns><c>true</c> if the view exists; otherwise, <c>false</c>.</returns>
    public Task<bool> DoesFilteredViewExistAsync(
        string? schemaName,
        string tableName,
        string viewName,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    ) => _methods.DoesFilteredViewExistAsync(_db, schemaName, tableName, viewName, tx, cancellationToken);

    /// <summary>
    /// Gets the names of the filtered views of a table.
    /// </summary>
    /// <typeparam name="T">The type representing the table.</typeparam>
    /// <param name="viewNameFilter">An optional filter, where <c>*</c> matches any text.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The names, as they are stored.</returns>
    public Task<List<string>> GetFilteredViewNamesAsync<T>(
        string? viewNameFilter = null,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    ) => GetFilteredViewNamesAsync(typeof(T), viewNameFilter, tx, cancellationToken);

    /// <summary>
    /// Gets the names of the filtered views of a table.
    /// </summary>
    /// <param name="type">The type representing the table.</param>
    /// <param name="viewNameFilter">An optional filter, where <c>*</c> matches any text.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The names, as they are stored.</returns>
    public Task<List<string>> GetFilteredViewNamesAsync(
        Type type,
        string? viewNameFilter = null,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        var (schemaName, tableName) = DmTableFactory.GetTableName(type);
        return GetFilteredViewNamesAsync(schemaName, tableName, viewNameFilter, tx, cancellationToken);
    }

    /// <summary>
    /// Gets the names of the filtered views of a table.
    /// </summary>
    /// <param name="schemaName">The schema name.</param>
    /// <param name="tableName">The table name.</param>
    /// <param name="viewNameFilter">An optional filter, where <c>*</c> matches any text.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The names, as they are stored.</returns>
    // Ahead of the (Type, filter) overload, so that GetFilteredViewNamesAsync(null, "table") is this one
    [OverloadResolutionPriority(1)]
    public Task<List<string>> GetFilteredViewNamesAsync(
        string? schemaName,
        string tableName,
        string? viewNameFilter = null,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    ) => _methods.GetFilteredViewNamesAsync(_db, schemaName, tableName, viewNameFilter, tx, cancellationToken);

    /// <summary>
    /// Gets the filtered views of a table. Other views are not listed.
    /// </summary>
    /// <typeparam name="T">The type representing the table.</typeparam>
    /// <param name="viewNameFilter">An optional filter, where <c>*</c> matches any text.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The views.</returns>
    public Task<List<DmMySqlFilteredView>> GetFilteredViewsAsync<T>(
        string? viewNameFilter = null,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    ) => GetFilteredViewsAsync(typeof(T), viewNameFilter, tx, cancellationToken);

    /// <summary>
    /// Gets the filtered views of a table. Other views are not listed.
    /// </summary>
    /// <param name="type">The type representing the table.</param>
    /// <param name="viewNameFilter">An optional filter, where <c>*</c> matches any text.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The views.</returns>
    public Task<List<DmMySqlFilteredView>> GetFilteredViewsAsync(
        Type type,
        string? viewNameFilter = null,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        var (schemaName, tableName) = DmTableFactory.GetTableName(type);
        return GetFilteredViewsAsync(schemaName, tableName, viewNameFilter, tx, cancellationToken);
    }

    /// <summary>
    /// Gets the filtered views of a table. Other views are not listed.
    /// </summary>
    /// <param name="schemaName">The schema name.</param>
    /// <param name="tableName">The table name.</param>
    /// <param name="viewNameFilter">An optional filter, where <c>*</c> matches any text.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The views.</returns>
    // Ahead of the (Type, filter) overload, so that GetFilteredViewsAsync(null, "table") is this one
    [OverloadResolutionPriority(1)]
    public Task<List<DmMySqlFilteredView>> GetFilteredViewsAsync(
        string? schemaName,
        string tableName,
        string? viewNameFilter = null,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    ) => _methods.GetFilteredViewsAsync(_db, schemaName, tableName, viewNameFilter, tx, cancellationToken);

    /// <summary>
    /// Gets a filtered view.
    /// </summary>
    /// <typeparam name="T">The type representing the table.</typeparam>
    /// <param name="viewName">The name of the view.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The view, or null if it does not exist.</returns>
    public Task<DmMySqlFilteredView?> GetFilteredViewAsync<T>(
        string viewName,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    ) => GetFilteredViewAsync(typeof(T), viewName, tx, cancellationToken);

    /// <summary>
    /// Gets a filtered view.
    /// </summary>
    /// <param name="type">The type representing the table.</param>
    /// <param name="viewName">The name of the view.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The view, or null if it does not exist.</returns>
    public Task<DmMySqlFilteredView?> GetFilteredViewAsync(
        Type type,
        string viewName,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        var (schemaName, tableName) = DmTableFactory.GetTableName(type);
        return GetFilteredViewAsync(schemaName, tableName, viewName, tx, cancellationToken);
    }

    /// <summary>
    /// Gets a filtered view.
    /// </summary>
    /// <param name="schemaName">The schema name.</param>
    /// <param name="tableName">The table name.</param>
    /// <param name="viewName">The name of the view.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The view, or null if it does not exist.</returns>
    public Task<DmMySqlFilteredView?> GetFilteredViewAsync(
        string? schemaName,
        string tableName,
        string viewName,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    ) => _methods.GetFilteredViewAsync(_db, schemaName, tableName, viewName, tx, cancellationToken);

    /// <summary>
    /// Creates a view that shows some of the rows of a table.
    /// </summary>
    /// <typeparam name="T">The type representing the table.</typeparam>
    /// <param name="view">The view.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns><c>true</c> if the view was created; <c>false</c> if any view has the name.</returns>
    public Task<bool> CreateFilteredViewIfNotExistsAsync<T>(
        DmMySqlFilteredView view,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    ) => CreateFilteredViewIfNotExistsAsync(typeof(T), view, tx, cancellationToken);

    /// <summary>
    /// Creates a view that shows some of the rows of a table.
    /// </summary>
    /// <param name="type">The type representing the table.</param>
    /// <param name="view">The view.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns><c>true</c> if the view was created; <c>false</c> if any view has the name.</returns>
    public Task<bool> CreateFilteredViewIfNotExistsAsync(
        Type type,
        DmMySqlFilteredView view,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        var (schemaName, tableName) = DmTableFactory.GetTableName(type);
        return CreateFilteredViewIfNotExistsAsync(schemaName, tableName, view, tx, cancellationToken);
    }

    /// <summary>
    /// Creates a view that shows some of the rows of a table.
    /// </summary>
    /// <param name="schemaName">The schema name.</param>
    /// <param name="tableName">The table name.</param>
    /// <param name="view">The view.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns><c>true</c> if the view was created; <c>false</c> if any view has the name.</returns>
    public Task<bool> CreateFilteredViewIfNotExistsAsync(
        string? schemaName,
        string tableName,
        DmMySqlFilteredView view,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    ) => _methods.CreateFilteredViewIfNotExistsAsync(_db, schemaName, tableName, view, tx, cancellationToken);

    /// <summary>
    /// Creates a view that shows some of the rows of a table.
    /// </summary>
    /// <typeparam name="T">The type representing the table.</typeparam>
    /// <param name="viewName">The name of the view.</param>
    /// <param name="where">The condition that decides which rows the view shows.</param>
    /// <param name="checkWrites">Whether a row that is written through the view must meet the condition too.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns><c>true</c> if the view was created; <c>false</c> if any view has the name.</returns>
    public Task<bool> CreateFilteredViewIfNotExistsAsync<T>(
        string viewName,
        string where,
        bool checkWrites = true,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    ) => CreateFilteredViewIfNotExistsAsync(typeof(T), viewName, where, checkWrites, tx, cancellationToken);

    /// <summary>
    /// Creates a view that shows some of the rows of a table.
    /// </summary>
    /// <param name="type">The type representing the table.</param>
    /// <param name="viewName">The name of the view.</param>
    /// <param name="where">The condition that decides which rows the view shows.</param>
    /// <param name="checkWrites">Whether a row that is written through the view must meet the condition too.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns><c>true</c> if the view was created; <c>false</c> if any view has the name.</returns>
    public Task<bool> CreateFilteredViewIfNotExistsAsync(
        Type type,
        string viewName,
        string where,
        bool checkWrites = true,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        var (schemaName, tableName) = DmTableFactory.GetTableName(type);
        return CreateFilteredViewIfNotExistsAsync(schemaName, tableName, viewName, where, checkWrites, tx, cancellationToken);
    }

    /// <summary>
    /// Creates a view that shows some of the rows of a table.
    /// </summary>
    /// <param name="schemaName">The schema name.</param>
    /// <param name="tableName">The table name.</param>
    /// <param name="viewName">The name of the view.</param>
    /// <param name="where">The condition that decides which rows the view shows.</param>
    /// <param name="checkWrites">Whether a row that is written through the view must meet the condition too.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns><c>true</c> if the view was created; <c>false</c> if any view has the name.</returns>
    public Task<bool> CreateFilteredViewIfNotExistsAsync(
        string? schemaName,
        string tableName,
        string viewName,
        string where,
        bool checkWrites = true,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    ) => _methods.CreateFilteredViewIfNotExistsAsync(_db, schemaName, tableName, viewName, where, checkWrites, tx, cancellationToken);

    /// <summary>
    /// Changes the filtered view with the same name. It gets the columns that the table has now, and keeps its permissions.
    /// </summary>
    /// <typeparam name="T">The type representing the table.</typeparam>
    /// <param name="view">The view as it should be.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns><c>true</c> if the view exists; otherwise, <c>false</c>.</returns>
    public Task<bool> AlterFilteredViewIfExistsAsync<T>(
        DmMySqlFilteredView view,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    ) => AlterFilteredViewIfExistsAsync(typeof(T), view, tx, cancellationToken);

    /// <summary>
    /// Changes the filtered view with the same name. It gets the columns that the table has now, and keeps its permissions.
    /// </summary>
    /// <param name="type">The type representing the table.</param>
    /// <param name="view">The view as it should be.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns><c>true</c> if the view exists; otherwise, <c>false</c>.</returns>
    public Task<bool> AlterFilteredViewIfExistsAsync(
        Type type,
        DmMySqlFilteredView view,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        var (schemaName, tableName) = DmTableFactory.GetTableName(type);
        return AlterFilteredViewIfExistsAsync(schemaName, tableName, view, tx, cancellationToken);
    }

    /// <summary>
    /// Changes the filtered view with the same name. It gets the columns that the table has now, and keeps its permissions.
    /// </summary>
    /// <param name="schemaName">The schema name.</param>
    /// <param name="tableName">The table name.</param>
    /// <param name="view">The view as it should be.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns><c>true</c> if the view exists; otherwise, <c>false</c>.</returns>
    public Task<bool> AlterFilteredViewIfExistsAsync(
        string? schemaName,
        string tableName,
        DmMySqlFilteredView view,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    ) => _methods.AlterFilteredViewIfExistsAsync(_db, schemaName, tableName, view, tx, cancellationToken);

    /// <summary>
    /// Renames a filtered view. Its permissions stay with the old name, so give them again on the new one.
    /// </summary>
    /// <typeparam name="T">The type representing the table.</typeparam>
    /// <param name="viewName">The name of the view.</param>
    /// <param name="newViewName">The new name.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns><c>true</c> if the view was renamed; otherwise, <c>false</c>.</returns>
    public Task<bool> RenameFilteredViewIfExistsAsync<T>(
        string viewName,
        string newViewName,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    ) => RenameFilteredViewIfExistsAsync(typeof(T), viewName, newViewName, tx, cancellationToken);

    /// <summary>
    /// Renames a filtered view. Its permissions stay with the old name, so give them again on the new one.
    /// </summary>
    /// <param name="type">The type representing the table.</param>
    /// <param name="viewName">The name of the view.</param>
    /// <param name="newViewName">The new name.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns><c>true</c> if the view was renamed; otherwise, <c>false</c>.</returns>
    public Task<bool> RenameFilteredViewIfExistsAsync(
        Type type,
        string viewName,
        string newViewName,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        var (schemaName, tableName) = DmTableFactory.GetTableName(type);
        return RenameFilteredViewIfExistsAsync(schemaName, tableName, viewName, newViewName, tx, cancellationToken);
    }

    /// <summary>
    /// Renames a filtered view. Its permissions stay with the old name, so give them again on the new one.
    /// </summary>
    /// <param name="schemaName">The schema name.</param>
    /// <param name="tableName">The table name.</param>
    /// <param name="viewName">The name of the view.</param>
    /// <param name="newViewName">The new name.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns><c>true</c> if the view was renamed; otherwise, <c>false</c>.</returns>
    public Task<bool> RenameFilteredViewIfExistsAsync(
        string? schemaName,
        string tableName,
        string viewName,
        string newViewName,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    ) => _methods.RenameFilteredViewIfExistsAsync(_db, schemaName, tableName, viewName, newViewName, tx, cancellationToken);

    /// <summary>
    /// Drops a filtered view.
    /// </summary>
    /// <typeparam name="T">The type representing the table.</typeparam>
    /// <param name="viewName">The name of the view.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns><c>true</c> if the view was dropped; otherwise, <c>false</c>.</returns>
    public Task<bool> DropFilteredViewIfExistsAsync<T>(
        string viewName,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    ) => DropFilteredViewIfExistsAsync(typeof(T), viewName, tx, cancellationToken);

    /// <summary>
    /// Drops a filtered view.
    /// </summary>
    /// <param name="type">The type representing the table.</param>
    /// <param name="viewName">The name of the view.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns><c>true</c> if the view was dropped; otherwise, <c>false</c>.</returns>
    public Task<bool> DropFilteredViewIfExistsAsync(
        Type type,
        string viewName,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        var (schemaName, tableName) = DmTableFactory.GetTableName(type);
        return DropFilteredViewIfExistsAsync(schemaName, tableName, viewName, tx, cancellationToken);
    }

    /// <summary>
    /// Drops a filtered view.
    /// </summary>
    /// <param name="schemaName">The schema name.</param>
    /// <param name="tableName">The table name.</param>
    /// <param name="viewName">The name of the view.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns><c>true</c> if the view was dropped; otherwise, <c>false</c>.</returns>
    public Task<bool> DropFilteredViewIfExistsAsync(
        string? schemaName,
        string tableName,
        string viewName,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    ) => _methods.DropFilteredViewIfExistsAsync(_db, schemaName, tableName, viewName, tx, cancellationToken);

    /// <summary>
    /// Gives a role or user permissions on a table or view.
    /// </summary>
    /// <typeparam name="T">The type representing the table.</typeparam>
    /// <param name="role">The role or user. A user can have a host, as <c>app@10.%</c>.</param>
    /// <param name="privileges">The permissions.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns><c>true</c> if the role was missing any of them; otherwise, <c>false</c>.</returns>
    public Task<bool> GrantAsync<T>(
        string role,
        DmMySqlTablePrivileges privileges,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    ) => GrantAsync(typeof(T), role, privileges, tx, cancellationToken);

    /// <summary>
    /// Gives a role or user permissions on a table or view.
    /// </summary>
    /// <param name="type">The type representing the table.</param>
    /// <param name="role">The role or user. A user can have a host, as <c>app@10.%</c>.</param>
    /// <param name="privileges">The permissions.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns><c>true</c> if the role was missing any of them; otherwise, <c>false</c>.</returns>
    public Task<bool> GrantAsync(
        Type type,
        string role,
        DmMySqlTablePrivileges privileges,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        var (schemaName, tableName) = DmTableFactory.GetTableName(type);
        return GrantAsync(schemaName, tableName, role, privileges, tx, cancellationToken);
    }

    /// <summary>
    /// Gives a role or user permissions on a table or view.
    /// </summary>
    /// <param name="schemaName">The schema name.</param>
    /// <param name="tableName">The table name.</param>
    /// <param name="role">The role or user. A user can have a host, as <c>app@10.%</c>.</param>
    /// <param name="privileges">The permissions.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns><c>true</c> if the role was missing any of them; otherwise, <c>false</c>.</returns>
    public Task<bool> GrantAsync(
        string? schemaName,
        string tableName,
        string role,
        DmMySqlTablePrivileges privileges,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    ) => _methods.GrantAsync(_db, schemaName, tableName, role, privileges, tx, cancellationToken);

    /// <summary>
    /// Checks whether a role or user was given permissions on a table or view. Permissions through a role, or on the whole database, do not count.
    /// </summary>
    /// <typeparam name="T">The type representing the table.</typeparam>
    /// <param name="role">The role or user. A user can have a host, as <c>app@10.%</c>.</param>
    /// <param name="privileges">The permissions.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns><c>true</c> if the role has all of the permissions; otherwise, <c>false</c>.</returns>
    public Task<bool> DoesGrantExistAsync<T>(
        string role,
        DmMySqlTablePrivileges privileges,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    ) => DoesGrantExistAsync(typeof(T), role, privileges, tx, cancellationToken);

    /// <summary>
    /// Checks whether a role or user was given permissions on a table or view. Permissions through a role, or on the whole database, do not count.
    /// </summary>
    /// <param name="type">The type representing the table.</param>
    /// <param name="role">The role or user. A user can have a host, as <c>app@10.%</c>.</param>
    /// <param name="privileges">The permissions.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns><c>true</c> if the role has all of the permissions; otherwise, <c>false</c>.</returns>
    public Task<bool> DoesGrantExistAsync(
        Type type,
        string role,
        DmMySqlTablePrivileges privileges,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        var (schemaName, tableName) = DmTableFactory.GetTableName(type);
        return DoesGrantExistAsync(schemaName, tableName, role, privileges, tx, cancellationToken);
    }

    /// <summary>
    /// Checks whether a role or user was given permissions on a table or view. Permissions through a role, or on the whole database, do not count.
    /// </summary>
    /// <param name="schemaName">The schema name.</param>
    /// <param name="tableName">The table name.</param>
    /// <param name="role">The role or user. A user can have a host, as <c>app@10.%</c>.</param>
    /// <param name="privileges">The permissions.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns><c>true</c> if the role has all of the permissions; otherwise, <c>false</c>.</returns>
    public Task<bool> DoesGrantExistAsync(
        string? schemaName,
        string tableName,
        string role,
        DmMySqlTablePrivileges privileges,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    ) => _methods.DoesGrantExistAsync(_db, schemaName, tableName, role, privileges, tx, cancellationToken);

    /// <summary>
    /// Gets the permissions that a role or user was given on a table or view.
    /// </summary>
    /// <typeparam name="T">The type representing the table.</typeparam>
    /// <param name="role">The role or user. A user can have a host, as <c>app@10.%</c>.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The permissions, or null if the role has none.</returns>
    public Task<DmMySqlGrant?> GetGrantAsync<T>(
        string role,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    ) => GetGrantAsync(typeof(T), role, tx, cancellationToken);

    /// <summary>
    /// Gets the permissions that a role or user was given on a table or view.
    /// </summary>
    /// <param name="type">The type representing the table.</param>
    /// <param name="role">The role or user. A user can have a host, as <c>app@10.%</c>.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The permissions, or null if the role has none.</returns>
    public Task<DmMySqlGrant?> GetGrantAsync(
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
    /// Gets the permissions that a role or user was given on a table or view.
    /// </summary>
    /// <param name="schemaName">The schema name.</param>
    /// <param name="tableName">The table name.</param>
    /// <param name="role">The role or user. A user can have a host, as <c>app@10.%</c>.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The permissions, or null if the role has none.</returns>
    public Task<DmMySqlGrant?> GetGrantAsync(
        string? schemaName,
        string tableName,
        string role,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    ) => _methods.GetGrantAsync(_db, schemaName, tableName, role, tx, cancellationToken);

    /// <summary>
    /// Gets the permissions that were given on a table or view.
    /// </summary>
    /// <typeparam name="T">The type representing the table.</typeparam>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The permissions of each role and user that has any.</returns>
    public Task<List<DmMySqlGrant>> GetGrantsAsync<T>(
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    ) => GetGrantsAsync(typeof(T), tx, cancellationToken);

    /// <summary>
    /// Gets the permissions that were given on a table or view.
    /// </summary>
    /// <param name="type">The type representing the table.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The permissions of each role and user that has any.</returns>
    public Task<List<DmMySqlGrant>> GetGrantsAsync(
        Type type,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        var (schemaName, tableName) = DmTableFactory.GetTableName(type);
        return GetGrantsAsync(schemaName, tableName, tx, cancellationToken);
    }

    /// <summary>
    /// Gets the permissions that were given on a table or view.
    /// </summary>
    /// <param name="schemaName">The schema name.</param>
    /// <param name="tableName">The table name.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The permissions of each role and user that has any.</returns>
    public Task<List<DmMySqlGrant>> GetGrantsAsync(
        string? schemaName,
        string tableName,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    ) => _methods.GetGrantsAsync(_db, schemaName, tableName, tx, cancellationToken);

    /// <summary>
    /// Takes permissions on a table or view away from a role or user.
    /// </summary>
    /// <typeparam name="T">The type representing the table.</typeparam>
    /// <param name="role">The role or user. A user can have a host, as <c>app@10.%</c>.</param>
    /// <param name="privileges">The permissions.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns><c>true</c> if the role had any of them; otherwise, <c>false</c>.</returns>
    public Task<bool> RevokeAsync<T>(
        string role,
        DmMySqlTablePrivileges privileges,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    ) => RevokeAsync(typeof(T), role, privileges, tx, cancellationToken);

    /// <summary>
    /// Takes permissions on a table or view away from a role or user.
    /// </summary>
    /// <param name="type">The type representing the table.</param>
    /// <param name="role">The role or user. A user can have a host, as <c>app@10.%</c>.</param>
    /// <param name="privileges">The permissions.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns><c>true</c> if the role had any of them; otherwise, <c>false</c>.</returns>
    public Task<bool> RevokeAsync(
        Type type,
        string role,
        DmMySqlTablePrivileges privileges,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        var (schemaName, tableName) = DmTableFactory.GetTableName(type);
        return RevokeAsync(schemaName, tableName, role, privileges, tx, cancellationToken);
    }

    /// <summary>
    /// Takes permissions on a table or view away from a role or user.
    /// </summary>
    /// <param name="schemaName">The schema name.</param>
    /// <param name="tableName">The table name.</param>
    /// <param name="role">The role or user. A user can have a host, as <c>app@10.%</c>.</param>
    /// <param name="privileges">The permissions.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns><c>true</c> if the role had any of them; otherwise, <c>false</c>.</returns>
    public Task<bool> RevokeAsync(
        string? schemaName,
        string tableName,
        string role,
        DmMySqlTablePrivileges privileges,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    ) => _methods.RevokeAsync(_db, schemaName, tableName, role, privileges, tx, cancellationToken);

    /// <summary>
    /// Checks whether the server has a role.
    /// </summary>
    /// <param name="roleName">The name of the role.</param>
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
    /// <param name="roleName">The name of the role.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The role, or null if it does not exist.</returns>
    public Task<DmMySqlRole?> GetRoleAsync(
        string roleName,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    ) => _methods.GetRoleAsync(_db, roleName, tx, cancellationToken);

    /// <summary>
    /// Gets the roles of the server.
    /// </summary>
    /// <param name="roleNameFilter">An optional filter, where <c>*</c> matches any text.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The roles.</returns>
    public Task<List<DmMySqlRole>> GetRolesAsync(
        string? roleNameFilter = null,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    ) => _methods.GetRolesAsync(_db, roleNameFilter, tx, cancellationToken);

    /// <summary>
    /// Gets the names of the roles of the server.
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
        DmMySqlRole role,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    ) => _methods.CreateRoleIfNotExistsAsync(_db, role, tx, cancellationToken);

    /// <summary>
    /// Creates a role.
    /// </summary>
    /// <param name="roleName">The name of the role.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns><c>true</c> if the role was created; otherwise, <c>false</c>.</returns>
    public Task<bool> CreateRoleIfNotExistsAsync(
        string roleName,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    ) => _methods.CreateRoleIfNotExistsAsync(_db, roleName, tx, cancellationToken);

    /// <summary>
    /// Renames a role. MySQL refuses after the role has members, and MariaDB cannot rename a role at all.
    /// </summary>
    /// <param name="roleName">The name of the role.</param>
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
    /// Drops a role. Its members lose the permissions that it gave them.
    /// </summary>
    /// <param name="roleName">The name of the role.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns><c>true</c> if the role was dropped; otherwise, <c>false</c>.</returns>
    public Task<bool> DropRoleIfExistsAsync(
        string roleName,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    ) => _methods.DropRoleIfExistsAsync(_db, roleName, tx, cancellationToken);

    /// <summary>
    /// Checks whether a user or role is a member of a role. Membership through another role does not count.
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
    /// Makes a user or role a member of a role, which gives it the permissions of the role.
    /// </summary>
    /// <param name="roleName">The name of the role.</param>
    /// <param name="memberName">The name of the member.</param>
    /// <param name="isDefault">Whether the role is active as soon as the user connects. A user has the permissions of another role only after SET ROLE. MariaDB allows one default role.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns><c>true</c> if the member was added; otherwise, <c>false</c>.</returns>
    public Task<bool> AddRoleMemberIfNotExistsAsync(
        string roleName,
        string memberName,
        bool isDefault = true,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    ) => _methods.AddRoleMemberIfNotExistsAsync(_db, roleName, memberName, isDefault, tx, cancellationToken);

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
    /// Checks whether the server has a user.
    /// </summary>
    /// <param name="userName">The name of the user.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns><c>true</c> if the user exists; otherwise, <c>false</c>.</returns>
    public Task<bool> DoesUserExistAsync(
        string userName,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    ) => _methods.DoesUserExistAsync(_db, userName, tx, cancellationToken);

    /// <summary>
    /// Gets a user.
    /// </summary>
    /// <param name="userName">The name of the user.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The user, or null if it does not exist.</returns>
    public Task<DmMySqlUser?> GetUserAsync(
        string userName,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    ) => _methods.GetUserAsync(_db, userName, tx, cancellationToken);

    /// <summary>
    /// Gets the users of the server, without those that the server has itself.
    /// </summary>
    /// <param name="userNameFilter">An optional filter, where <c>*</c> matches any text.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The users.</returns>
    public Task<List<DmMySqlUser>> GetUsersAsync(
        string? userNameFilter = null,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    ) => _methods.GetUsersAsync(_db, userNameFilter, tx, cancellationToken);

    /// <summary>
    /// Gets the names of the users of the server, without those that the server has itself.
    /// </summary>
    /// <param name="userNameFilter">An optional filter, where <c>*</c> matches any text.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The names.</returns>
    public Task<List<string>> GetUserNamesAsync(
        string? userNameFilter = null,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    ) => _methods.GetUserNamesAsync(_db, userNameFilter, tx, cancellationToken);

    /// <summary>
    /// Creates a user. It needs a password. Add a host to the name to limit where it can connect from, as <c>app@10.%</c>.
    /// </summary>
    /// <param name="user">The user.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns><c>true</c> if the user was created; otherwise, <c>false</c>.</returns>
    public Task<bool> CreateUserIfNotExistsAsync(
        DmMySqlUser user,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    ) => _methods.CreateUserIfNotExistsAsync(_db, user, tx, cancellationToken);

    /// <summary>
    /// Creates a user. It needs a password. Add a host to the name to limit where it can connect from, as <c>app@10.%</c>.
    /// </summary>
    /// <param name="userName">The name of the user.</param>
    /// <param name="password">The password.</param>
    /// <param name="isLocked">Whether the server refuses the user.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns><c>true</c> if the user was created; otherwise, <c>false</c>.</returns>
    public Task<bool> CreateUserIfNotExistsAsync(
        string userName,
        string password,
        bool isLocked = false,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    ) => _methods.CreateUserIfNotExistsAsync(_db, userName, password, isLocked, tx, cancellationToken);

    /// <summary>
    /// Changes the user with the same name. Without a password, the user keeps the one it has.
    /// </summary>
    /// <param name="user">The user as it should be.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns><c>true</c> if the user exists; otherwise, <c>false</c>.</returns>
    public Task<bool> AlterUserIfExistsAsync(
        DmMySqlUser user,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    ) => _methods.AlterUserIfExistsAsync(_db, user, tx, cancellationToken);

    /// <summary>
    /// Renames a user. Its permissions and roles follow the new name.
    /// </summary>
    /// <param name="userName">The name of the user.</param>
    /// <param name="newUserName">The new name.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns><c>true</c> if the user was renamed; otherwise, <c>false</c>.</returns>
    public Task<bool> RenameUserIfExistsAsync(
        string userName,
        string newUserName,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    ) => _methods.RenameUserIfExistsAsync(_db, userName, newUserName, tx, cancellationToken);

    /// <summary>
    /// Drops a user.
    /// </summary>
    /// <param name="userName">The name of the user.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns><c>true</c> if the user was dropped; otherwise, <c>false</c>.</returns>
    public Task<bool> DropUserIfExistsAsync(
        string userName,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    ) => _methods.DropUserIfExistsAsync(_db, userName, tx, cancellationToken);

    /// <summary>
    /// Checks whether there is a function that only returns a session value.
    /// </summary>
    /// <param name="schemaName">The schema name.</param>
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
    /// Gets a function that only returns a session value.
    /// </summary>
    /// <param name="schemaName">The schema name.</param>
    /// <param name="functionName">The name of the function.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The function, or null if it does not exist.</returns>
    public Task<DmMySqlSessionValueFunction?> GetSessionValueFunctionAsync(
        string? schemaName,
        string functionName,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    ) => _methods.GetSessionValueFunctionAsync(_db, schemaName, functionName, tx, cancellationToken);

    /// <summary>
    /// Gets the functions that only return a session value.
    /// </summary>
    /// <param name="schemaName">The schema name.</param>
    /// <param name="functionNameFilter">An optional filter, where <c>*</c> matches any text.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The functions.</returns>
    public Task<List<DmMySqlSessionValueFunction>> GetSessionValueFunctionsAsync(
        string? schemaName,
        string? functionNameFilter = null,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    ) => _methods.GetSessionValueFunctionsAsync(_db, schemaName, functionNameFilter, tx, cancellationToken);

    /// <summary>
    /// Gets the names of the functions that only return a session value.
    /// </summary>
    /// <param name="schemaName">The schema name.</param>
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
    /// Creates a function that returns a session value, for the conditions of filtered views. A view cannot read a session variable directly.
    /// </summary>
    /// <param name="schemaName">The schema name.</param>
    /// <param name="functionName">The name of the function.</param>
    /// <param name="sessionValueName">The name of the session value, such as <c>organization_id</c>.</param>
    /// <param name="valueType">The type of the value: Guid, string, short, int, long, decimal or DateOnly.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns><c>true</c> if the function was created; <c>false</c> if any function has the name.</returns>
    public Task<bool> CreateSessionValueFunctionIfNotExistsAsync(
        string? schemaName,
        string functionName,
        string sessionValueName,
        Type valueType,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    ) => _methods.CreateSessionValueFunctionIfNotExistsAsync(_db, schemaName, functionName, sessionValueName, valueType, tx, cancellationToken);

    /// <summary>
    /// Creates a function that returns a session value, for the conditions of filtered views.
    /// </summary>
    /// <param name="function">The function.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns><c>true</c> if the function was created; <c>false</c> if any function has the name.</returns>
    public Task<bool> CreateSessionValueFunctionIfNotExistsAsync(
        DmMySqlSessionValueFunction function,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    ) => _methods.CreateSessionValueFunctionIfNotExistsAsync(_db, function, tx, cancellationToken);

    /// <summary>
    /// Renames a function that only returns a session value. Views that use it do not follow the new name.
    /// </summary>
    /// <param name="schemaName">The schema name.</param>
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
    /// Drops a function that only returns a session value. Views that use it stop working.
    /// </summary>
    /// <param name="schemaName">The schema name.</param>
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
    /// Creates a trigger if it does not exist.
    /// </summary>
    /// <typeparam name="T">The type representing the table.</typeparam>
    /// <param name="triggerName">The name of the trigger.</param>
    /// <param name="timing">When the trigger runs.</param>
    /// <param name="events">What the trigger runs for.</param>
    /// <param name="body">The body. DapperMatic writes <c>BEGIN</c> and <c>END</c> around it.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns><c>true</c> if the trigger was created; otherwise, <c>false</c>.</returns>
    public Task<bool> CreateTriggerIfNotExistsAsync<T>(
        string triggerName,
        DmMySqlTriggerTiming timing,
        DmMySqlTriggerEvents events,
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
    /// <param name="body">The body. DapperMatic writes <c>BEGIN</c> and <c>END</c> around it.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns><c>true</c> if the trigger was created; otherwise, <c>false</c>.</returns>
    public Task<bool> CreateTriggerIfNotExistsAsync(
        Type type,
        string triggerName,
        DmMySqlTriggerTiming timing,
        DmMySqlTriggerEvents events,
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
    /// <param name="body">The body. DapperMatic writes <c>BEGIN</c> and <c>END</c> around it.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns><c>true</c> if the trigger was created; otherwise, <c>false</c>.</returns>
    public Task<bool> CreateTriggerIfNotExistsAsync(
        string? schemaName,
        string tableName,
        string triggerName,
        DmMySqlTriggerTiming timing,
        DmMySqlTriggerEvents events,
        string body,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    ) =>
        CreateTriggerIfNotExistsAsync(
            schemaName,
            tableName,
            new DmMySqlTrigger(triggerName, timing, events, body),
            tx,
            cancellationToken
        );

    /// <summary>
    /// Creates a function if it does not exist.
    /// </summary>
    /// <param name="schemaName">The schema of the function, or null for the default schema.</param>
    /// <param name="functionName">The name of the function.</param>
    /// <param name="returns">The type of the result, such as <c>varchar(100)</c>.</param>
    /// <param name="body">The body: a <c>RETURN</c> statement, or several statements.</param>
    /// <param name="parameters">The parameters as SQL, without the parentheses around them.</param>
    /// <param name="isDeterministic">Whether the result is always the same for the same arguments.</param>
    /// <param name="dataAccess">What the function does with data.</param>
    /// <param name="isSecurityInvoker">Whether the function uses the permissions of the user that calls it. The default is those of the user that created it.</param>
    /// <param name="comment">A comment.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns><c>true</c> if the function was created; otherwise, <c>false</c>.</returns>
    public Task<bool> CreateFunctionIfNotExistsAsync(
        string? schemaName,
        string functionName,
        string returns,
        string body,
        string? parameters = null,
        bool isDeterministic = false,
        DmMySqlFunctionDataAccess dataAccess = DmMySqlFunctionDataAccess.ContainsSql,
        bool isSecurityInvoker = false,
        string? comment = null,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    ) =>
        CreateFunctionIfNotExistsAsync(
            new DmMySqlFunction(
                schemaName,
                functionName,
                returns,
                body,
                parameters,
                isDeterministic,
                dataAccess,
                isSecurityInvoker,
                comment
            ),
            tx,
            cancellationToken
        );
}

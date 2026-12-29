using System.Data;
using MJCZone.DapperMatic.Interfaces;
using MJCZone.DapperMatic.Models;

namespace MJCZone.DapperMatic.Providers.MySql;

/// <summary>
/// Interface for MySQL specific database methods.
/// </summary>
public interface IMySqlMethods : IDatabaseMethods
{
    /// <summary>
    /// Checks whether a table has a filtered view that DapperMatic created.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="schemaName">The schema name.</param>
    /// <param name="tableName">The table name.</param>
    /// <param name="viewName">The name of the view.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns><c>true</c> if the view exists; otherwise, <c>false</c>.</returns>
    Task<bool> DoesFilteredViewExistAsync(
        IDbConnection db,
        string? schemaName,
        string tableName,
        string viewName,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    );

    /// <summary>
    /// Gets the names of the filtered views of a table.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="schemaName">The schema name.</param>
    /// <param name="tableName">The table name.</param>
    /// <param name="viewNameFilter">An optional filter, where <c>*</c> matches any text.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The names, as they are stored.</returns>
    Task<List<string>> GetFilteredViewNamesAsync(
        IDbConnection db,
        string? schemaName,
        string tableName,
        string? viewNameFilter = null,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    );

    /// <summary>
    /// Gets the filtered views of a table. Other views are not listed.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="schemaName">The schema name.</param>
    /// <param name="tableName">The table name.</param>
    /// <param name="viewNameFilter">An optional filter, where <c>*</c> matches any text.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The views.</returns>
    Task<List<DmMySqlFilteredView>> GetFilteredViewsAsync(
        IDbConnection db,
        string? schemaName,
        string tableName,
        string? viewNameFilter = null,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    );

    /// <summary>
    /// Gets a filtered view.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="schemaName">The schema name.</param>
    /// <param name="tableName">The table name.</param>
    /// <param name="viewName">The name of the view.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The view, or null if it does not exist.</returns>
    Task<DmMySqlFilteredView?> GetFilteredViewAsync(
        IDbConnection db,
        string? schemaName,
        string tableName,
        string viewName,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    );

    /// <summary>
    /// Creates a view that shows some of the rows of a table.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="schemaName">The schema name.</param>
    /// <param name="tableName">The table name.</param>
    /// <param name="view">The view.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns><c>true</c> if the view was created; <c>false</c> if any view has the name.</returns>
    Task<bool> CreateFilteredViewIfNotExistsAsync(
        IDbConnection db,
        string? schemaName,
        string tableName,
        DmMySqlFilteredView view,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    );

    /// <summary>
    /// Creates a view that shows some of the rows of a table.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="schemaName">The schema name.</param>
    /// <param name="tableName">The table name.</param>
    /// <param name="viewName">The name of the view.</param>
    /// <param name="where">The condition that decides which rows the view shows.</param>
    /// <param name="checkWrites">Whether a row that is written through the view must meet the condition too.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns><c>true</c> if the view was created; <c>false</c> if any view has the name.</returns>
    Task<bool> CreateFilteredViewIfNotExistsAsync(
        IDbConnection db,
        string? schemaName,
        string tableName,
        string viewName,
        string where,
        bool checkWrites = true,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    );

    /// <summary>
    /// Changes the filtered view with the same name. It gets the columns that the table has now, and keeps its permissions.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="schemaName">The schema name.</param>
    /// <param name="tableName">The table name.</param>
    /// <param name="view">The view as it should be.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns><c>true</c> if the view exists; otherwise, <c>false</c>.</returns>
    Task<bool> AlterFilteredViewIfExistsAsync(
        IDbConnection db,
        string? schemaName,
        string tableName,
        DmMySqlFilteredView view,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    );

    /// <summary>
    /// Renames a filtered view. Its permissions stay with the old name, so give them again on the new one.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="schemaName">The schema name.</param>
    /// <param name="tableName">The table name.</param>
    /// <param name="viewName">The name of the view.</param>
    /// <param name="newViewName">The new name.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns><c>true</c> if the view was renamed; otherwise, <c>false</c>.</returns>
    Task<bool> RenameFilteredViewIfExistsAsync(
        IDbConnection db,
        string? schemaName,
        string tableName,
        string viewName,
        string newViewName,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    );

    /// <summary>
    /// Drops a filtered view.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="schemaName">The schema name.</param>
    /// <param name="tableName">The table name.</param>
    /// <param name="viewName">The name of the view.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns><c>true</c> if the view was dropped; otherwise, <c>false</c>.</returns>
    Task<bool> DropFilteredViewIfExistsAsync(
        IDbConnection db,
        string? schemaName,
        string tableName,
        string viewName,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    );

    /// <summary>
    /// Gives a role or user permissions on a table or view.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="schemaName">The schema name.</param>
    /// <param name="tableName">The table name.</param>
    /// <param name="role">The role or user. A user can have a host, as <c>app@10.%</c>.</param>
    /// <param name="privileges">The permissions.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns><c>true</c> if the role was missing any of them; otherwise, <c>false</c>.</returns>
    Task<bool> GrantAsync(
        IDbConnection db,
        string? schemaName,
        string tableName,
        string role,
        DmMySqlTablePrivileges privileges,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    );

    /// <summary>
    /// Checks whether a role or user was given permissions on a table or view. Permissions through a role, or on the whole database, do not count.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="schemaName">The schema name.</param>
    /// <param name="tableName">The table name.</param>
    /// <param name="role">The role or user. A user can have a host, as <c>app@10.%</c>.</param>
    /// <param name="privileges">The permissions.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns><c>true</c> if the role has all of the permissions; otherwise, <c>false</c>.</returns>
    Task<bool> DoesGrantExistAsync(
        IDbConnection db,
        string? schemaName,
        string tableName,
        string role,
        DmMySqlTablePrivileges privileges,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    );

    /// <summary>
    /// Gets the permissions that a role or user was given on a table or view.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="schemaName">The schema name.</param>
    /// <param name="tableName">The table name.</param>
    /// <param name="role">The role or user. A user can have a host, as <c>app@10.%</c>.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The permissions, or null if the role has none.</returns>
    Task<DmMySqlGrant?> GetGrantAsync(
        IDbConnection db,
        string? schemaName,
        string tableName,
        string role,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    );

    /// <summary>
    /// Gets the permissions that were given on a table or view.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="schemaName">The schema name.</param>
    /// <param name="tableName">The table name.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The permissions of each role and user that has any.</returns>
    Task<List<DmMySqlGrant>> GetGrantsAsync(
        IDbConnection db,
        string? schemaName,
        string tableName,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    );

    /// <summary>
    /// Takes permissions on a table or view away from a role or user.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="schemaName">The schema name.</param>
    /// <param name="tableName">The table name.</param>
    /// <param name="role">The role or user. A user can have a host, as <c>app@10.%</c>.</param>
    /// <param name="privileges">The permissions.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns><c>true</c> if the role had any of them; otherwise, <c>false</c>.</returns>
    Task<bool> RevokeAsync(
        IDbConnection db,
        string? schemaName,
        string tableName,
        string role,
        DmMySqlTablePrivileges privileges,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    );

    /// <summary>
    /// Checks whether the server has a role.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="roleName">The name of the role.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns><c>true</c> if the role exists; otherwise, <c>false</c>.</returns>
    Task<bool> DoesRoleExistAsync(
        IDbConnection db,
        string roleName,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    );

    /// <summary>
    /// Gets a role.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="roleName">The name of the role.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The role, or null if it does not exist.</returns>
    Task<DmMySqlRole?> GetRoleAsync(
        IDbConnection db,
        string roleName,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    );

    /// <summary>
    /// Gets the roles of the server.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="roleNameFilter">An optional filter, where <c>*</c> matches any text.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The roles.</returns>
    Task<List<DmMySqlRole>> GetRolesAsync(
        IDbConnection db,
        string? roleNameFilter = null,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    );

    /// <summary>
    /// Gets the names of the roles of the server.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="roleNameFilter">An optional filter, where <c>*</c> matches any text.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The names.</returns>
    Task<List<string>> GetRoleNamesAsync(
        IDbConnection db,
        string? roleNameFilter = null,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    );

    /// <summary>
    /// Creates a role.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="role">The role.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns><c>true</c> if the role was created; otherwise, <c>false</c>.</returns>
    Task<bool> CreateRoleIfNotExistsAsync(
        IDbConnection db,
        DmMySqlRole role,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    );

    /// <summary>
    /// Creates a role.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="roleName">The name of the role.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns><c>true</c> if the role was created; otherwise, <c>false</c>.</returns>
    Task<bool> CreateRoleIfNotExistsAsync(
        IDbConnection db,
        string roleName,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    );

    /// <summary>
    /// Renames a role. MySQL refuses after the role has members, and MariaDB cannot rename a role at all.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="roleName">The name of the role.</param>
    /// <param name="newRoleName">The new name.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns><c>true</c> if the role was renamed; otherwise, <c>false</c>.</returns>
    Task<bool> RenameRoleIfExistsAsync(
        IDbConnection db,
        string roleName,
        string newRoleName,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    );

    /// <summary>
    /// Drops a role. Its members lose the permissions that it gave them.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="roleName">The name of the role.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns><c>true</c> if the role was dropped; otherwise, <c>false</c>.</returns>
    Task<bool> DropRoleIfExistsAsync(
        IDbConnection db,
        string roleName,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    );

    /// <summary>
    /// Checks whether a user or role is a member of a role. Membership through another role does not count.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="roleName">The name of the role.</param>
    /// <param name="memberName">The name of the member.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns><c>true</c> if it is a member; otherwise, <c>false</c>.</returns>
    Task<bool> DoesRoleMemberExistAsync(
        IDbConnection db,
        string roleName,
        string memberName,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    );

    /// <summary>
    /// Gets the names of the members of a role.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="roleName">The name of the role.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The names.</returns>
    Task<List<string>> GetRoleMemberNamesAsync(
        IDbConnection db,
        string roleName,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    );

    /// <summary>
    /// Makes a user or role a member of a role, which gives it the permissions of the role.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="roleName">The name of the role.</param>
    /// <param name="memberName">The name of the member.</param>
    /// <param name="isDefault">Whether the role is active as soon as the user connects. A user has the permissions of another role only after SET ROLE. MariaDB allows one default role.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns><c>true</c> if the member was added; otherwise, <c>false</c>.</returns>
    Task<bool> AddRoleMemberIfNotExistsAsync(
        IDbConnection db,
        string roleName,
        string memberName,
        bool isDefault = true,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    );

    /// <summary>
    /// Removes a member from a role.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="roleName">The name of the role.</param>
    /// <param name="memberName">The name of the member.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns><c>true</c> if the member was removed; otherwise, <c>false</c>.</returns>
    Task<bool> RemoveRoleMemberIfExistsAsync(
        IDbConnection db,
        string roleName,
        string memberName,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    );

    /// <summary>
    /// Checks whether the server has a user.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="userName">The name of the user.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns><c>true</c> if the user exists; otherwise, <c>false</c>.</returns>
    Task<bool> DoesUserExistAsync(
        IDbConnection db,
        string userName,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    );

    /// <summary>
    /// Gets a user.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="userName">The name of the user.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The user, or null if it does not exist.</returns>
    Task<DmMySqlUser?> GetUserAsync(
        IDbConnection db,
        string userName,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    );

    /// <summary>
    /// Gets the users of the server, without those that the server has itself.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="userNameFilter">An optional filter, where <c>*</c> matches any text.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The users.</returns>
    Task<List<DmMySqlUser>> GetUsersAsync(
        IDbConnection db,
        string? userNameFilter = null,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    );

    /// <summary>
    /// Gets the names of the users of the server, without those that the server has itself.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="userNameFilter">An optional filter, where <c>*</c> matches any text.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The names.</returns>
    Task<List<string>> GetUserNamesAsync(
        IDbConnection db,
        string? userNameFilter = null,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    );

    /// <summary>
    /// Creates a user. It needs a password. Add a host to the name to limit where it can connect from, as <c>app@10.%</c>.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="user">The user.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns><c>true</c> if the user was created; otherwise, <c>false</c>.</returns>
    Task<bool> CreateUserIfNotExistsAsync(
        IDbConnection db,
        DmMySqlUser user,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    );

    /// <summary>
    /// Creates a user. It needs a password. Add a host to the name to limit where it can connect from, as <c>app@10.%</c>.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="userName">The name of the user.</param>
    /// <param name="password">The password.</param>
    /// <param name="isLocked">Whether the server refuses the user.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns><c>true</c> if the user was created; otherwise, <c>false</c>.</returns>
    Task<bool> CreateUserIfNotExistsAsync(
        IDbConnection db,
        string userName,
        string password,
        bool isLocked = false,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    );

    /// <summary>
    /// Changes the user with the same name. Without a password, the user keeps the one it has.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="user">The user as it should be.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns><c>true</c> if the user exists; otherwise, <c>false</c>.</returns>
    Task<bool> AlterUserIfExistsAsync(
        IDbConnection db,
        DmMySqlUser user,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    );

    /// <summary>
    /// Renames a user. Its permissions and roles follow the new name.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="userName">The name of the user.</param>
    /// <param name="newUserName">The new name.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns><c>true</c> if the user was renamed; otherwise, <c>false</c>.</returns>
    Task<bool> RenameUserIfExistsAsync(
        IDbConnection db,
        string userName,
        string newUserName,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    );

    /// <summary>
    /// Drops a user.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="userName">The name of the user.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns><c>true</c> if the user was dropped; otherwise, <c>false</c>.</returns>
    Task<bool> DropUserIfExistsAsync(
        IDbConnection db,
        string userName,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    );

    /// <summary>
    /// Checks whether there is a function that only returns a session value.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="schemaName">The schema name.</param>
    /// <param name="functionName">The name of the function.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns><c>true</c> if the function exists; otherwise, <c>false</c>.</returns>
    Task<bool> DoesSessionValueFunctionExistAsync(
        IDbConnection db,
        string? schemaName,
        string functionName,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    );

    /// <summary>
    /// Gets a function that only returns a session value.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="schemaName">The schema name.</param>
    /// <param name="functionName">The name of the function.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The function, or null if it does not exist.</returns>
    Task<DmMySqlSessionValueFunction?> GetSessionValueFunctionAsync(
        IDbConnection db,
        string? schemaName,
        string functionName,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    );

    /// <summary>
    /// Gets the functions that only return a session value.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="schemaName">The schema name.</param>
    /// <param name="functionNameFilter">An optional filter, where <c>*</c> matches any text.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The functions.</returns>
    Task<List<DmMySqlSessionValueFunction>> GetSessionValueFunctionsAsync(
        IDbConnection db,
        string? schemaName,
        string? functionNameFilter = null,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    );

    /// <summary>
    /// Gets the names of the functions that only return a session value.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="schemaName">The schema name.</param>
    /// <param name="functionNameFilter">An optional filter, where <c>*</c> matches any text.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The names.</returns>
    Task<List<string>> GetSessionValueFunctionNamesAsync(
        IDbConnection db,
        string? schemaName,
        string? functionNameFilter = null,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    );

    /// <summary>
    /// Creates a function that returns a session value, for the conditions of filtered views. A view cannot read a session variable directly.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="schemaName">The schema name.</param>
    /// <param name="functionName">The name of the function.</param>
    /// <param name="sessionValueName">The name of the session value, such as <c>organization_id</c>.</param>
    /// <param name="valueType">The type of the value: Guid, string, short, int, long, decimal or DateOnly.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns><c>true</c> if the function was created; <c>false</c> if any function has the name.</returns>
    Task<bool> CreateSessionValueFunctionIfNotExistsAsync(
        IDbConnection db,
        string? schemaName,
        string functionName,
        string sessionValueName,
        Type valueType,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    );

    /// <summary>
    /// Creates a function that returns a session value, for the conditions of filtered views.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="function">The function.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns><c>true</c> if the function was created; <c>false</c> if any function has the name.</returns>
    Task<bool> CreateSessionValueFunctionIfNotExistsAsync(
        IDbConnection db,
        DmMySqlSessionValueFunction function,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    );

    /// <summary>
    /// Renames a function that only returns a session value. Views that use it do not follow the new name.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="schemaName">The schema name.</param>
    /// <param name="functionName">The name of the function.</param>
    /// <param name="newFunctionName">The new name.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns><c>true</c> if the function was renamed; otherwise, <c>false</c>.</returns>
    Task<bool> RenameSessionValueFunctionIfExistsAsync(
        IDbConnection db,
        string? schemaName,
        string functionName,
        string newFunctionName,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    );

    /// <summary>
    /// Drops a function that only returns a session value. Views that use it stop working.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="schemaName">The schema name.</param>
    /// <param name="functionName">The name of the function.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns><c>true</c> if the function was dropped; otherwise, <c>false</c>.</returns>
    Task<bool> DropSessionValueFunctionIfExistsAsync(
        IDbConnection db,
        string? schemaName,
        string functionName,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    );
}

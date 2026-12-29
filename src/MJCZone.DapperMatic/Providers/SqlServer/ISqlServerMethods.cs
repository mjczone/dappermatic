using System.Data;
using MJCZone.DapperMatic.Interfaces;
using MJCZone.DapperMatic.Models;

namespace MJCZone.DapperMatic.Providers.SqlServer;

/// <summary>
/// Interface for SQL Server specific database methods.
/// </summary>
public interface ISqlServerMethods : IDatabaseMethods
{
    /// <summary>
    /// Checks whether a table has a policy.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="schemaName">The schema name.</param>
    /// <param name="tableName">The table name.</param>
    /// <param name="policyName">The name of the policy.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns><c>true</c> if the policy exists; otherwise, <c>false</c>.</returns>
    Task<bool> DoesPolicyExistAsync(
        IDbConnection db,
        string? schemaName,
        string tableName,
        string policyName,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    );

    /// <summary>
    /// Gets the names of the policies on a table.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="schemaName">The schema name.</param>
    /// <param name="tableName">The table name.</param>
    /// <param name="policyNameFilter">An optional filter, where <c>*</c> matches any text.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The names, as they are stored.</returns>
    Task<List<string>> GetPolicyNamesAsync(
        IDbConnection db,
        string? schemaName,
        string tableName,
        string? policyNameFilter = null,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    );

    /// <summary>
    /// Gets the policies on a table.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="schemaName">The schema name.</param>
    /// <param name="tableName">The table name.</param>
    /// <param name="policyNameFilter">An optional filter, where <c>*</c> matches any text.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The policies. A condition that DapperMatic did not create is the call of its function.</returns>
    Task<List<DmSqlServerPolicy>> GetPoliciesAsync(
        IDbConnection db,
        string? schemaName,
        string tableName,
        string? policyNameFilter = null,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    );

    /// <summary>
    /// Gets a policy.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="schemaName">The schema name.</param>
    /// <param name="tableName">The table name.</param>
    /// <param name="policyName">The name of the policy.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The policy, or null if it does not exist. A condition that DapperMatic did not create is the call of its function.</returns>
    Task<DmSqlServerPolicy?> GetPolicyAsync(
        IDbConnection db,
        string? schemaName,
        string tableName,
        string policyName,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    );

    /// <summary>
    /// Creates a policy, and a function for each condition.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="schemaName">The schema name.</param>
    /// <param name="tableName">The table name.</param>
    /// <param name="policy">The policy.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns><c>true</c> if the policy was created; otherwise, <c>false</c>.</returns>
    Task<bool> CreatePolicyIfNotExistsAsync(
        IDbConnection db,
        string? schemaName,
        string tableName,
        DmSqlServerPolicy policy,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    );

    /// <summary>
    /// Creates a policy, and a function for each condition.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="schemaName">The schema name.</param>
    /// <param name="tableName">The table name.</param>
    /// <param name="policyName">The name of the policy.</param>
    /// <param name="filter">The condition that decides which rows a command can see.</param>
    /// <param name="block">The condition that decides which rows any command can write. Use it, or the ones for each command.</param>
    /// <param name="blockInsert">The condition that a new row must meet.</param>
    /// <param name="blockUpdate">The condition that a changed row must meet with its new values.</param>
    /// <param name="blockUpdateBefore">The condition that a row must meet, with its old values, to be changed.</param>
    /// <param name="blockDelete">The condition that a row must meet to be deleted.</param>
    /// <param name="isEnabled">Whether SQL Server applies the policy.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns><c>true</c> if the policy was created; otherwise, <c>false</c>.</returns>
    Task<bool> CreatePolicyIfNotExistsAsync(
        IDbConnection db,
        string? schemaName,
        string tableName,
        string policyName,
        string? filter,
        string? block = null,
        string? blockInsert = null,
        string? blockUpdate = null,
        string? blockUpdateBefore = null,
        string? blockDelete = null,
        bool isEnabled = true,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    );

    /// <summary>
    /// Changes the policy with the same name. It is dropped and created again, in one transaction.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="schemaName">The schema name.</param>
    /// <param name="tableName">The table name.</param>
    /// <param name="policy">The policy as it should be.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns><c>true</c> if the policy exists; otherwise, <c>false</c>.</returns>
    Task<bool> AlterPolicyIfExistsAsync(
        IDbConnection db,
        string? schemaName,
        string tableName,
        DmSqlServerPolicy policy,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    );

    /// <summary>
    /// Turns a policy on or off. While it is off, everyone with permissions on the table sees every row.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="schemaName">The schema name.</param>
    /// <param name="tableName">The table name.</param>
    /// <param name="policyName">The name of the policy.</param>
    /// <param name="isEnabled">Whether SQL Server applies the policy.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns><c>true</c> if the policy exists; otherwise, <c>false</c>.</returns>
    Task<bool> SetPolicyEnabledIfExistsAsync(
        IDbConnection db,
        string? schemaName,
        string tableName,
        string policyName,
        bool isEnabled,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    );

    /// <summary>
    /// Renames a policy, and the functions that DapperMatic created for it.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="schemaName">The schema name.</param>
    /// <param name="tableName">The table name.</param>
    /// <param name="policyName">The name of the policy.</param>
    /// <param name="newPolicyName">The new name.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns><c>true</c> if the policy was renamed; otherwise, <c>false</c>.</returns>
    Task<bool> RenamePolicyIfExistsAsync(
        IDbConnection db,
        string? schemaName,
        string tableName,
        string policyName,
        string newPolicyName,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    );

    /// <summary>
    /// Drops a policy, and the functions that DapperMatic created for it. Everyone with permissions on the table then sees every row.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="schemaName">The schema name.</param>
    /// <param name="tableName">The table name.</param>
    /// <param name="policyName">The name of the policy.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns><c>true</c> if the policy was dropped; otherwise, <c>false</c>.</returns>
    Task<bool> DropPolicyIfExistsAsync(
        IDbConnection db,
        string? schemaName,
        string tableName,
        string policyName,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    );

    /// <summary>
    /// Gives a role or user permissions on a table. This takes the place of a denial.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="schemaName">The schema name.</param>
    /// <param name="tableName">The table name.</param>
    /// <param name="role">The role or user, or <c>public</c> for everyone.</param>
    /// <param name="privileges">The permissions.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns><c>true</c> if the role was missing any of them; otherwise, <c>false</c>.</returns>
    Task<bool> GrantAsync(
        IDbConnection db,
        string? schemaName,
        string tableName,
        string role,
        DmSqlServerTablePrivileges privileges,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    );

    /// <summary>
    /// Checks whether a role or user was given permissions on a table. Permissions through another role do not count.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="schemaName">The schema name.</param>
    /// <param name="tableName">The table name.</param>
    /// <param name="role">The role or user, or <c>public</c> for everyone.</param>
    /// <param name="privileges">The permissions.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns><c>true</c> if the role has all of the permissions; otherwise, <c>false</c>.</returns>
    Task<bool> DoesGrantExistAsync(
        IDbConnection db,
        string? schemaName,
        string tableName,
        string role,
        DmSqlServerTablePrivileges privileges,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    );

    /// <summary>
    /// Gets the permissions that a role or user was given on a table.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="schemaName">The schema name.</param>
    /// <param name="tableName">The table name.</param>
    /// <param name="role">The role or user, or <c>public</c> for everyone.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The permissions, or null if the role has none.</returns>
    Task<DmSqlServerGrant?> GetGrantAsync(
        IDbConnection db,
        string? schemaName,
        string tableName,
        string role,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    );

    /// <summary>
    /// Gets the permissions that were given on a table.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="schemaName">The schema name.</param>
    /// <param name="tableName">The table name.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The permissions of each role and user that has any.</returns>
    Task<List<DmSqlServerGrant>> GetGrantsAsync(
        IDbConnection db,
        string? schemaName,
        string tableName,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    );

    /// <summary>
    /// Denies a role or user permissions on a table. A denial counts for more than any permission.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="schemaName">The schema name.</param>
    /// <param name="tableName">The table name.</param>
    /// <param name="role">The role or user, or <c>public</c> for everyone.</param>
    /// <param name="privileges">The permissions.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns><c>true</c> if any of them was not denied yet; otherwise, <c>false</c>.</returns>
    Task<bool> DenyAsync(
        IDbConnection db,
        string? schemaName,
        string tableName,
        string role,
        DmSqlServerTablePrivileges privileges,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    );

    /// <summary>
    /// Checks whether a role or user is denied permissions on a table.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="schemaName">The schema name.</param>
    /// <param name="tableName">The table name.</param>
    /// <param name="role">The role or user, or <c>public</c> for everyone.</param>
    /// <param name="privileges">The permissions.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns><c>true</c> if all of the permissions are denied; otherwise, <c>false</c>.</returns>
    Task<bool> DoesDenialExistAsync(
        IDbConnection db,
        string? schemaName,
        string tableName,
        string role,
        DmSqlServerTablePrivileges privileges,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    );

    /// <summary>
    /// Gets the permissions that a role or user is denied on a table.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="schemaName">The schema name.</param>
    /// <param name="tableName">The table name.</param>
    /// <param name="role">The role or user, or <c>public</c> for everyone.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The denied permissions, or null if there are none.</returns>
    Task<DmSqlServerGrant?> GetDenialAsync(
        IDbConnection db,
        string? schemaName,
        string tableName,
        string role,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    );

    /// <summary>
    /// Gets the permissions that are denied on a table.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="schemaName">The schema name.</param>
    /// <param name="tableName">The table name.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The denied permissions of each role and user that has any.</returns>
    Task<List<DmSqlServerGrant>> GetDenialsAsync(
        IDbConnection db,
        string? schemaName,
        string tableName,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    );

    /// <summary>
    /// Takes permissions, or their denial, on a table away from a role or user.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="schemaName">The schema name.</param>
    /// <param name="tableName">The table name.</param>
    /// <param name="role">The role or user, or <c>public</c> for everyone.</param>
    /// <param name="privileges">The permissions.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns><c>true</c> if the role had any of them; otherwise, <c>false</c>.</returns>
    Task<bool> RevokeAsync(
        IDbConnection db,
        string? schemaName,
        string tableName,
        string role,
        DmSqlServerTablePrivileges privileges,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    );

    /// <summary>
    /// Checks whether the database has a role.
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
    Task<DmSqlServerRole?> GetRoleAsync(
        IDbConnection db,
        string roleName,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    );

    /// <summary>
    /// Gets the roles of the database, without those that SQL Server has itself.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="roleNameFilter">An optional filter, where <c>*</c> matches any text.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The roles.</returns>
    Task<List<DmSqlServerRole>> GetRolesAsync(
        IDbConnection db,
        string? roleNameFilter = null,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    );

    /// <summary>
    /// Gets the names of the roles of the database, without those that SQL Server has itself.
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
        DmSqlServerRole role,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    );

    /// <summary>
    /// Creates a role.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="roleName">The name of the role.</param>
    /// <param name="owner">The user or role that owns the role.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns><c>true</c> if the role was created; otherwise, <c>false</c>.</returns>
    Task<bool> CreateRoleIfNotExistsAsync(
        IDbConnection db,
        string roleName,
        string? owner = null,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    );

    /// <summary>
    /// Changes the owner of the role with the same name.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="role">The role as it should be.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns><c>true</c> if the role exists; otherwise, <c>false</c>.</returns>
    Task<bool> AlterRoleIfExistsAsync(
        IDbConnection db,
        DmSqlServerRole role,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    );

    /// <summary>
    /// Renames a role. Its permissions and members follow the new name.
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
    /// Drops a role, and removes its members from it first.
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
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns><c>true</c> if the member was added; otherwise, <c>false</c>.</returns>
    Task<bool> AddRoleMemberIfNotExistsAsync(
        IDbConnection db,
        string roleName,
        string memberName,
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
    /// Checks whether the server has a login.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="loginName">The name of the login.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns><c>true</c> if the login exists; otherwise, <c>false</c>.</returns>
    Task<bool> DoesLoginExistAsync(
        IDbConnection db,
        string loginName,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    );

    /// <summary>
    /// Gets a login.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="loginName">The name of the login.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The login, or null if it does not exist.</returns>
    Task<DmSqlServerLogin?> GetLoginAsync(
        IDbConnection db,
        string loginName,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    );

    /// <summary>
    /// Gets the logins of the server, only those with a password, and without those that SQL Server has itself.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="loginNameFilter">An optional filter, where <c>*</c> matches any text.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The logins.</returns>
    Task<List<DmSqlServerLogin>> GetLoginsAsync(
        IDbConnection db,
        string? loginNameFilter = null,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    );

    /// <summary>
    /// Gets the names of the logins of the server, only those with a password, and without those that SQL Server has itself.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="loginNameFilter">An optional filter, where <c>*</c> matches any text.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The names.</returns>
    Task<List<string>> GetLoginNamesAsync(
        IDbConnection db,
        string? loginNameFilter = null,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    );

    /// <summary>
    /// Creates a login. It needs a password.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="login">The login.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns><c>true</c> if the login was created; otherwise, <c>false</c>.</returns>
    Task<bool> CreateLoginIfNotExistsAsync(
        IDbConnection db,
        DmSqlServerLogin login,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    );

    /// <summary>
    /// Creates a login. It needs a password.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="loginName">The name of the login.</param>
    /// <param name="password">The password.</param>
    /// <param name="defaultDatabase">The database that a connection starts in when it does not name one.</param>
    /// <param name="isEnabled">Whether the login can connect.</param>
    /// <param name="checksPasswordPolicy">Whether the password must meet the password policy of the server.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns><c>true</c> if the login was created; otherwise, <c>false</c>.</returns>
    Task<bool> CreateLoginIfNotExistsAsync(
        IDbConnection db,
        string loginName,
        string password,
        string? defaultDatabase = null,
        bool isEnabled = true,
        bool checksPasswordPolicy = true,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    );

    /// <summary>
    /// Changes the login with the same name. Without a password, the login keeps the one it has.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="login">The login as it should be.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns><c>true</c> if the login exists; otherwise, <c>false</c>.</returns>
    Task<bool> AlterLoginIfExistsAsync(
        IDbConnection db,
        DmSqlServerLogin login,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    );

    /// <summary>
    /// Renames a login. The users that it connects as follow the new name.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="loginName">The name of the login.</param>
    /// <param name="newLoginName">The new name.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns><c>true</c> if the login was renamed; otherwise, <c>false</c>.</returns>
    Task<bool> RenameLoginIfExistsAsync(
        IDbConnection db,
        string loginName,
        string newLoginName,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    );

    /// <summary>
    /// Drops a login. The users that it connects as stay, and nothing connects as them any more.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="loginName">The name of the login.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns><c>true</c> if the login was dropped; otherwise, <c>false</c>.</returns>
    Task<bool> DropLoginIfExistsAsync(
        IDbConnection db,
        string loginName,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    );

    /// <summary>
    /// Checks whether the database has a user.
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
    Task<DmSqlServerUser?> GetUserAsync(
        IDbConnection db,
        string userName,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    );

    /// <summary>
    /// Gets the users of the database, without those that SQL Server has itself.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="userNameFilter">An optional filter, where <c>*</c> matches any text.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The users.</returns>
    Task<List<DmSqlServerUser>> GetUsersAsync(
        IDbConnection db,
        string? userNameFilter = null,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    );

    /// <summary>
    /// Gets the names of the users of the database, without those that SQL Server has itself.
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
    /// Creates a user.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="user">The user.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns><c>true</c> if the user was created; otherwise, <c>false</c>.</returns>
    Task<bool> CreateUserIfNotExistsAsync(
        IDbConnection db,
        DmSqlServerUser user,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    );

    /// <summary>
    /// Creates a user.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="userName">The name of the user.</param>
    /// <param name="loginName">The login that connects as this user, or null when none does.</param>
    /// <param name="defaultSchema">The schema of names that a query does not qualify.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns><c>true</c> if the user was created; otherwise, <c>false</c>.</returns>
    Task<bool> CreateUserIfNotExistsAsync(
        IDbConnection db,
        string userName,
        string? loginName = null,
        string? defaultSchema = null,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    );

    /// <summary>
    /// Changes the login and the default schema of the user with the same name. What is null stays as it is.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="user">The user as it should be.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns><c>true</c> if the user exists; otherwise, <c>false</c>.</returns>
    Task<bool> AlterUserIfExistsAsync(
        IDbConnection db,
        DmSqlServerUser user,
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
    /// Drops a user. SQL Server refuses while the user owns anything.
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
}

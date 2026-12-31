using System.Data;
using MJCZone.DapperMatic.Interfaces;
using MJCZone.DapperMatic.Models;

namespace MJCZone.DapperMatic.Providers.PostgreSql;

/// <summary>
/// Interface for PostgreSQL specific database methods.
/// </summary>
public interface IPostgreSqlMethods : IDatabaseMethods
{
    /// <summary>
    /// Creates an index if it does not exist, and can build it while other connections keep writing to the table.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="index">The index: a <see cref="DmPostgreSqlIndex"/>, or a <see cref="DmIndex"/>.</param>
    /// <param name="isConcurrent">
    /// Whether to build the index with <c>CONCURRENTLY</c>. That takes longer, but does not block writes. PostgreSQL refuses it in a
    /// transaction. When the build fails, DapperMatic drops the incomplete index that PostgreSQL leaves.
    /// </param>
    /// <param name="tx">The database transaction, which must be null when <paramref name="isConcurrent"/> is true.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns><c>true</c> if the index was created; otherwise, <c>false</c>.</returns>
    Task<bool> CreateIndexIfNotExistsAsync(
        IDbConnection db,
        DmIndex index,
        bool isConcurrent,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    );

    /// <summary>
    /// Checks whether a table has an exclusion constraint.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="schemaName">The schema name.</param>
    /// <param name="tableName">The table name.</param>
    /// <param name="constraintName">The name of the constraint.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns><c>true</c> if the constraint exists; otherwise, <c>false</c>.</returns>
    Task<bool> DoesExclusionConstraintExistAsync(
        IDbConnection db,
        string? schemaName,
        string tableName,
        string constraintName,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    );

    /// <summary>
    /// Gets the names of the exclusion constraints on a table.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="schemaName">The schema name.</param>
    /// <param name="tableName">The table name.</param>
    /// <param name="constraintNameFilter">An optional filter, where <c>*</c> matches any text.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The names, as they are stored.</returns>
    Task<List<string>> GetExclusionConstraintNamesAsync(
        IDbConnection db,
        string? schemaName,
        string tableName,
        string? constraintNameFilter = null,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    );

    /// <summary>
    /// Gets the exclusion constraints on a table.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="schemaName">The schema name.</param>
    /// <param name="tableName">The table name.</param>
    /// <param name="constraintNameFilter">An optional filter, where <c>*</c> matches any text.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The constraints, as PostgreSQL writes them.</returns>
    Task<List<DmPostgreSqlExclusionConstraint>> GetExclusionConstraintsAsync(
        IDbConnection db,
        string? schemaName,
        string tableName,
        string? constraintNameFilter = null,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    );

    /// <summary>
    /// Gets an exclusion constraint.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="schemaName">The schema name.</param>
    /// <param name="tableName">The table name.</param>
    /// <param name="constraintName">The name of the constraint.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The constraint, as PostgreSQL writes it, or null if it does not exist.</returns>
    Task<DmPostgreSqlExclusionConstraint?> GetExclusionConstraintAsync(
        IDbConnection db,
        string? schemaName,
        string tableName,
        string constraintName,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    );

    /// <summary>
    /// Creates an exclusion constraint. PostgreSQL refuses it when rows in the table break it.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="schemaName">The schema name.</param>
    /// <param name="tableName">The table name.</param>
    /// <param name="constraint">The constraint.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns><c>true</c> if the constraint was created; otherwise, <c>false</c>.</returns>
    Task<bool> CreateExclusionConstraintIfNotExistsAsync(
        IDbConnection db,
        string? schemaName,
        string tableName,
        DmPostgreSqlExclusionConstraint constraint,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    );

    /// <summary>
    /// Creates an exclusion constraint. PostgreSQL refuses it when rows in the table break it.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="schemaName">The schema name.</param>
    /// <param name="tableName">The table name.</param>
    /// <param name="constraintName">The name of the constraint.</param>
    /// <param name="definition">What follows <c>EXCLUDE</c> in SQL, such as <c>USING gist (room_id WITH =, during WITH &amp;&amp;)</c>.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns><c>true</c> if the constraint was created; otherwise, <c>false</c>.</returns>
    Task<bool> CreateExclusionConstraintIfNotExistsAsync(
        IDbConnection db,
        string? schemaName,
        string tableName,
        string constraintName,
        string definition,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    );

    /// <summary>
    /// Replaces the exclusion constraint with the same name, in one transaction.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="schemaName">The schema name.</param>
    /// <param name="tableName">The table name.</param>
    /// <param name="constraint">The constraint as it should be.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns><c>true</c> if the constraint exists; otherwise, <c>false</c>.</returns>
    Task<bool> AlterExclusionConstraintIfExistsAsync(
        IDbConnection db,
        string? schemaName,
        string tableName,
        DmPostgreSqlExclusionConstraint constraint,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    );

    /// <summary>
    /// Renames an exclusion constraint.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="schemaName">The schema name.</param>
    /// <param name="tableName">The table name.</param>
    /// <param name="constraintName">The name of the constraint.</param>
    /// <param name="newConstraintName">The new name.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns><c>true</c> if the constraint was renamed; otherwise, <c>false</c>.</returns>
    Task<bool> RenameExclusionConstraintIfExistsAsync(
        IDbConnection db,
        string? schemaName,
        string tableName,
        string constraintName,
        string newConstraintName,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    );

    /// <summary>
    /// Drops an exclusion constraint.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="schemaName">The schema name.</param>
    /// <param name="tableName">The table name.</param>
    /// <param name="constraintName">The name of the constraint.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns><c>true</c> if the constraint was dropped; otherwise, <c>false</c>.</returns>
    Task<bool> DropExclusionConstraintIfExistsAsync(
        IDbConnection db,
        string? schemaName,
        string tableName,
        string constraintName,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    );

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
    /// <returns>The policies, with their conditions as PostgreSQL rewrote them.</returns>
    Task<List<DmPostgreSqlPolicy>> GetPoliciesAsync(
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
    /// <returns>The policy, with its conditions as PostgreSQL rewrote them, or null if it does not exist.</returns>
    Task<DmPostgreSqlPolicy?> GetPolicyAsync(
        IDbConnection db,
        string? schemaName,
        string tableName,
        string policyName,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    );

    /// <summary>
    /// Creates a policy, and turns on row-level security for the table if it is off.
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
        DmPostgreSqlPolicy policy,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    );

    /// <summary>
    /// Creates a policy, and turns on row-level security for the table if it is off.
    /// </summary>
    /// <param name="db">The database connection.</param>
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
    Task<bool> CreatePolicyIfNotExistsAsync(
        IDbConnection db,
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
    );

    /// <summary>
    /// Changes the policy with the same name. A change that PostgreSQL has no command for drops the policy and creates it again, in one transaction.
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
        DmPostgreSqlPolicy policy,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    );

    /// <summary>
    /// Renames a policy.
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
    /// Drops a policy. Row-level security stays on, so without any other policy the table shows no rows.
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
    /// Gets whether row-level security is on for a table.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="schemaName">The schema name.</param>
    /// <param name="tableName">The table name.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>Whether the policies apply, and whether they also apply to the owner of the table.</returns>
    Task<(bool IsEnabled, bool IsForced)> GetRowSecurityAsync(
        IDbConnection db,
        string? schemaName,
        string tableName,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    );

    /// <summary>
    /// Turns row-level security on or off for a table.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="schemaName">The schema name.</param>
    /// <param name="tableName">The table name.</param>
    /// <param name="isEnabled">Whether the policies apply. When this is <c>false</c>, every role with permissions on the table sees every row.</param>
    /// <param name="isForced">Whether the policies also apply to the owner of the table, or null to leave that as it is.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns><c>true</c> if anything changed; otherwise, <c>false</c>.</returns>
    Task<bool> SetRowSecurityAsync(
        IDbConnection db,
        string? schemaName,
        string tableName,
        bool isEnabled,
        bool? isForced = null,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    );

    /// <summary>
    /// Gives a role permissions on a table. The role can then also use the schema of the table, and the sequences of its columns when it can add rows.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="schemaName">The schema name.</param>
    /// <param name="tableName">The table name.</param>
    /// <param name="role">The role, exactly as it is named, or <c>PUBLIC</c> for every role.</param>
    /// <param name="privileges">The permissions.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns><c>true</c> if the role was missing any of them; otherwise, <c>false</c>.</returns>
    Task<bool> GrantAsync(
        IDbConnection db,
        string? schemaName,
        string tableName,
        string role,
        DmPostgreSqlTablePrivileges privileges,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    );

    /// <summary>
    /// Checks whether a role was given permissions on a table. Permissions through another role do not count.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="schemaName">The schema name.</param>
    /// <param name="tableName">The table name.</param>
    /// <param name="role">The role, exactly as it is named, or <c>PUBLIC</c> for every role.</param>
    /// <param name="privileges">The permissions.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns><c>true</c> if the role has all of the permissions; otherwise, <c>false</c>.</returns>
    Task<bool> DoesGrantExistAsync(
        IDbConnection db,
        string? schemaName,
        string tableName,
        string role,
        DmPostgreSqlTablePrivileges privileges,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    );

    /// <summary>
    /// Gets the permissions of a role on a table.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="schemaName">The schema name.</param>
    /// <param name="tableName">The table name.</param>
    /// <param name="role">The role, exactly as it is named, or <c>PUBLIC</c> for every role.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The permissions, or null if the role has none.</returns>
    Task<DmPostgreSqlGrant?> GetGrantAsync(
        IDbConnection db,
        string? schemaName,
        string tableName,
        string role,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    );

    /// <summary>
    /// Gets the permissions on a table.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="schemaName">The schema name.</param>
    /// <param name="tableName">The table name.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The permissions of each role that has any, the owner included.</returns>
    Task<List<DmPostgreSqlGrant>> GetGrantsAsync(
        IDbConnection db,
        string? schemaName,
        string tableName,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    );

    /// <summary>
    /// Takes permissions on a table away from a role. Its use of the schema and the sequences stays.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="schemaName">The schema name.</param>
    /// <param name="tableName">The table name.</param>
    /// <param name="role">The role, exactly as it is named, or <c>PUBLIC</c> for every role.</param>
    /// <param name="privileges">The permissions.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns><c>true</c> if the role had any of them; otherwise, <c>false</c>.</returns>
    Task<bool> RevokeAsync(
        IDbConnection db,
        string? schemaName,
        string tableName,
        string role,
        DmPostgreSqlTablePrivileges privileges,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    );

    /// <summary>
    /// Creates a function that returns a session value set with <c>DmSession</c>, or null when it is not set. Policies compare rows with it.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="schemaName">The schema of the function.</param>
    /// <param name="functionName">The name of the function.</param>
    /// <param name="sessionValueName">The name of the session value, such as <c>app.organization_id</c>.</param>
    /// <param name="valueType">The type of the value, such as <c>typeof(Guid)</c>. An array type is for a list of values.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns><c>true</c> if the function was created; otherwise, <c>false</c>.</returns>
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
    /// Creates a function that returns a session value.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="function">The function.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns><c>true</c> if the function was created; otherwise, <c>false</c>.</returns>
    Task<bool> CreateSessionValueFunctionIfNotExistsAsync(
        IDbConnection db,
        DmPostgreSqlSessionValueFunction function,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    );

    /// <summary>
    /// Checks whether a function that returns a session value exists.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="schemaName">The schema of the function.</param>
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
    /// Gets a function that returns a session value.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="schemaName">The schema of the function.</param>
    /// <param name="functionName">The name of the function.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The function, or null if it does not exist.</returns>
    Task<DmPostgreSqlSessionValueFunction?> GetSessionValueFunctionAsync(
        IDbConnection db,
        string? schemaName,
        string functionName,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    );

    /// <summary>
    /// Gets the functions of a schema that return a session value.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="schemaName">The schema.</param>
    /// <param name="functionNameFilter">An optional filter, where <c>*</c> matches any text.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The functions.</returns>
    Task<List<DmPostgreSqlSessionValueFunction>> GetSessionValueFunctionsAsync(
        IDbConnection db,
        string? schemaName,
        string? functionNameFilter = null,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    );

    /// <summary>
    /// Gets the names of the functions of a schema that return a session value.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="schemaName">The schema.</param>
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
    /// Renames a function that returns a session value. Policies that use it follow the new name.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="schemaName">The schema of the function.</param>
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
    /// Drops a function that returns a session value. PostgreSQL refuses while a policy uses it.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="schemaName">The schema of the function.</param>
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

    /// <summary>
    /// Checks whether a view reads its tables with the permissions and policies of the role that queries it.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="schemaName">The schema of the view.</param>
    /// <param name="viewName">The name of the view.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns><c>true</c> if it does; <c>false</c> if it uses those of its owner, or does not exist.</returns>
    Task<bool> IsSecurityInvokerViewAsync(
        IDbConnection db,
        string? schemaName,
        string viewName,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    );

    /// <summary>
    /// Makes a view read its tables with the permissions and policies of the role that queries it, or with those of its owner. This needs PostgreSQL 15 or later.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="schemaName">The schema of the view.</param>
    /// <param name="viewName">The name of the view.</param>
    /// <param name="isSecurityInvoker">Whether to use those of the role that queries it.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns><c>true</c> if the view exists; otherwise, <c>false</c>.</returns>
    Task<bool> SetSecurityInvokerIfViewExistsAsync(
        IDbConnection db,
        string? schemaName,
        string viewName,
        bool isSecurityInvoker,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    );

    /// <summary>
    /// Takes every permission in a schema, and on the schema itself, away from a role. A role that has permissions cannot be dropped.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="schemaName">The schema.</param>
    /// <param name="role">The role, exactly as it is named, or <c>PUBLIC</c> for every role.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns><c>true</c> if the schema and the role exist; otherwise, <c>false</c>.</returns>
    Task<bool> RevokeAllInSchemaAsync(
        IDbConnection db,
        string? schemaName,
        string role,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    );

    /// <summary>
    /// Checks whether the server has a role.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="roleName">The name of the role. Uppercase and lowercase letters are different.</param>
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
    /// <param name="roleName">The name of the role. Uppercase and lowercase letters are different.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The role, or null if it does not exist.</returns>
    Task<DmPostgreSqlRole?> GetRoleAsync(
        IDbConnection db,
        string roleName,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    );

    /// <summary>
    /// Gets the roles of the server, without those that PostgreSQL has itself.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="roleNameFilter">An optional filter, where <c>*</c> matches any text.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The roles.</returns>
    Task<List<DmPostgreSqlRole>> GetRolesAsync(
        IDbConnection db,
        string? roleNameFilter = null,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    );

    /// <summary>
    /// Gets the names of the roles of the server, without those that PostgreSQL has itself.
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
        DmPostgreSqlRole role,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    );

    /// <summary>
    /// Creates a role.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="roleName">The name of the role. Uppercase and lowercase letters are different.</param>
    /// <param name="canLogin">Whether the role can connect to the server.</param>
    /// <param name="password">The password. Only its hash is sent to the server.</param>
    /// <param name="bypassesRowSecurity">Whether no policy applies to the role.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns><c>true</c> if the role was created; otherwise, <c>false</c>.</returns>
    Task<bool> CreateRoleIfNotExistsAsync(
        IDbConnection db,
        string roleName,
        bool canLogin = false,
        string? password = null,
        bool bypassesRowSecurity = false,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    );

    /// <summary>
    /// Changes the role with the same name. Without a password, the role keeps the one it has.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="role">The role as it should be.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns><c>true</c> if the role exists; otherwise, <c>false</c>.</returns>
    Task<bool> AlterRoleIfExistsAsync(
        IDbConnection db,
        DmPostgreSqlRole role,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    );

    /// <summary>
    /// Renames a role. Its permissions and policies follow the new name.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="roleName">The name of the role. Uppercase and lowercase letters are different.</param>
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
    /// Drops a role. PostgreSQL refuses while the role owns anything, has permissions or is in a policy.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="roleName">The name of the role. Uppercase and lowercase letters are different.</param>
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
    /// Creates a view that reads its tables with the permissions and policies of the role that queries it, and not those of its owner. This needs PostgreSQL 15 or later.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="schemaName">The schema of the view.</param>
    /// <param name="viewName">The name of the view.</param>
    /// <param name="definition">The query of the view.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns><c>true</c> if the view was created; otherwise, <c>false</c>.</returns>
    Task<bool> CreateSecurityInvokerViewIfNotExistsAsync(
        IDbConnection db,
        string? schemaName,
        string viewName,
        string definition,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    );

    /// <summary>
    /// Checks whether a role is a member of a role. Membership through another role does not count.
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
    /// Makes a role a member of a role, which gives it the permissions of the role.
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
    /// Checks whether an enum type exists.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="schemaName">The schema name.</param>
    /// <param name="enumName">The name of the enum type.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns><c>true</c> if the enum type exists; otherwise, <c>false</c>.</returns>
    Task<bool> DoesEnumExistAsync(
        IDbConnection db,
        string? schemaName,
        string enumName,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    );

    /// <summary>
    /// Gets the names of the enum types.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="schemaName">The schema name.</param>
    /// <param name="enumNameFilter">An optional filter, where <c>*</c> matches any text.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The names, as they are stored.</returns>
    Task<List<string>> GetEnumNamesAsync(
        IDbConnection db,
        string? schemaName,
        string? enumNameFilter = null,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    );

    /// <summary>
    /// Gets the enum types.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="schemaName">The schema name.</param>
    /// <param name="enumNameFilter">An optional filter, where <c>*</c> matches any text.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The enum types.</returns>
    Task<List<DmPostgreSqlEnum>> GetEnumsAsync(
        IDbConnection db,
        string? schemaName,
        string? enumNameFilter = null,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    );

    /// <summary>
    /// Gets an enum type.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="schemaName">The schema name.</param>
    /// <param name="enumName">The name of the enum type.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The enum type, or null if it does not exist.</returns>
    Task<DmPostgreSqlEnum?> GetEnumAsync(
        IDbConnection db,
        string? schemaName,
        string enumName,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    );

    /// <summary>
    /// Creates an enum type, with the casts that Dapper needs to write its values.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="enumeration">The enum type.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns><c>true</c> if the enum type was created; otherwise, <c>false</c>.</returns>
    Task<bool> CreateEnumIfNotExistsAsync(
        IDbConnection db,
        DmPostgreSqlEnum enumeration,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    );

    /// <summary>
    /// Creates an enum type, with the casts that Dapper needs to write its values.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="schemaName">The schema name.</param>
    /// <param name="enumName">The name of the enum type.</param>
    /// <param name="labels">The values, in the order in which PostgreSQL sorts them.</param>
    /// <param name="hasCasts">Whether to create the casts that Dapper needs to write the values.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns><c>true</c> if the enum type was created; otherwise, <c>false</c>.</returns>
    Task<bool> CreateEnumIfNotExistsAsync(
        IDbConnection db,
        string? schemaName,
        string enumName,
        IEnumerable<string> labels,
        bool hasCasts = true,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    );

    /// <summary>
    /// Changes an enum type to match the one you give: adds and renames values, and creates the casts. PostgreSQL cannot remove a value, so that throws. A new value cannot be used in the same transaction.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="enumeration">The enum type as it should be.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns><c>true</c> if the enum type exists; otherwise, <c>false</c>.</returns>
    Task<bool> AlterEnumIfExistsAsync(
        IDbConnection db,
        DmPostgreSqlEnum enumeration,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    );

    /// <summary>
    /// Renames an enum type. The columns that use it keep it.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="schemaName">The schema name.</param>
    /// <param name="enumName">The name of the enum type.</param>
    /// <param name="newEnumName">The new name.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns><c>true</c> if the enum type was renamed; otherwise, <c>false</c>.</returns>
    Task<bool> RenameEnumIfExistsAsync(
        IDbConnection db,
        string? schemaName,
        string enumName,
        string newEnumName,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    );

    /// <summary>
    /// Drops an enum type and its casts. PostgreSQL refuses while a column uses it.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="schemaName">The schema name.</param>
    /// <param name="enumName">The name of the enum type.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns><c>true</c> if the enum type was dropped; otherwise, <c>false</c>.</returns>
    Task<bool> DropEnumIfExistsAsync(
        IDbConnection db,
        string? schemaName,
        string enumName,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    );

    /// <summary>
    /// Checks whether a domain exists.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="schemaName">The schema name.</param>
    /// <param name="domainName">The name of the domain.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns><c>true</c> if the domain exists; otherwise, <c>false</c>.</returns>
    Task<bool> DoesDomainExistAsync(
        IDbConnection db,
        string? schemaName,
        string domainName,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    );

    /// <summary>
    /// Gets the names of the domains.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="schemaName">The schema name.</param>
    /// <param name="domainNameFilter">An optional filter, where <c>*</c> matches any text.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The names, as they are stored.</returns>
    Task<List<string>> GetDomainNamesAsync(
        IDbConnection db,
        string? schemaName,
        string? domainNameFilter = null,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    );

    /// <summary>
    /// Gets the domains.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="schemaName">The schema name.</param>
    /// <param name="domainNameFilter">An optional filter, where <c>*</c> matches any text.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The domains.</returns>
    Task<List<DmPostgreSqlDomain>> GetDomainsAsync(
        IDbConnection db,
        string? schemaName,
        string? domainNameFilter = null,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    );

    /// <summary>
    /// Gets a domain.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="schemaName">The schema name.</param>
    /// <param name="domainName">The name of the domain.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The domain, or null if it does not exist.</returns>
    Task<DmPostgreSqlDomain?> GetDomainAsync(
        IDbConnection db,
        string? schemaName,
        string domainName,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    );

    /// <summary>
    /// Creates a domain.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="domain">The domain.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns><c>true</c> if the domain was created; otherwise, <c>false</c>.</returns>
    Task<bool> CreateDomainIfNotExistsAsync(
        IDbConnection db,
        DmPostgreSqlDomain domain,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    );

    /// <summary>
    /// Creates a domain.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="schemaName">The schema name.</param>
    /// <param name="domainName">The name of the domain.</param>
    /// <param name="dataType">The type that it is based on, such as <c>varchar(80)</c>.</param>
    /// <param name="check">The condition for the values, which it calls <c>VALUE</c>.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns><c>true</c> if the domain was created; otherwise, <c>false</c>.</returns>
    Task<bool> CreateDomainIfNotExistsAsync(
        IDbConnection db,
        string? schemaName,
        string domainName,
        string dataType,
        string? check = null,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    );

    /// <summary>
    /// Changes the check, the default and NOT NULL of a domain to match the one you give. PostgreSQL refuses when rows break the check. It cannot change the type, so that throws.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="domain">The domain as it should be.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns><c>true</c> if the domain exists; otherwise, <c>false</c>.</returns>
    Task<bool> AlterDomainIfExistsAsync(
        IDbConnection db,
        DmPostgreSqlDomain domain,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    );

    /// <summary>
    /// Renames a domain. The columns that use it keep it.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="schemaName">The schema name.</param>
    /// <param name="domainName">The name of the domain.</param>
    /// <param name="newDomainName">The new name.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns><c>true</c> if the domain was renamed; otherwise, <c>false</c>.</returns>
    Task<bool> RenameDomainIfExistsAsync(
        IDbConnection db,
        string? schemaName,
        string domainName,
        string newDomainName,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    );

    /// <summary>
    /// Drops a domain. PostgreSQL refuses while a column uses it.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="schemaName">The schema name.</param>
    /// <param name="domainName">The name of the domain.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns><c>true</c> if the domain was dropped; otherwise, <c>false</c>.</returns>
    Task<bool> DropDomainIfExistsAsync(
        IDbConnection db,
        string? schemaName,
        string domainName,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    );

    /// <summary>
    /// Checks whether an extension exists.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="extensionName">The name of the extension.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns><c>true</c> if the extension exists; otherwise, <c>false</c>.</returns>
    Task<bool> DoesExtensionExistAsync(
        IDbConnection db,
        string extensionName,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    );

    /// <summary>
    /// Gets the names of the extensions.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="extensionNameFilter">An optional filter, where <c>*</c> matches any text.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The names, as they are stored.</returns>
    Task<List<string>> GetExtensionNamesAsync(
        IDbConnection db,
        string? extensionNameFilter = null,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    );

    /// <summary>
    /// Gets the installed extensions.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="extensionNameFilter">An optional filter, where <c>*</c> matches any text.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The extensions.</returns>
    Task<List<DmPostgreSqlExtension>> GetExtensionsAsync(
        IDbConnection db,
        string? extensionNameFilter = null,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    );

    /// <summary>
    /// Gets an extension.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="extensionName">The name of the extension.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The extension, or null if it does not exist.</returns>
    Task<DmPostgreSqlExtension?> GetExtensionAsync(
        IDbConnection db,
        string extensionName,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    );

    /// <summary>
    /// Creates an extension, and the extensions that it needs.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="extension">The extension.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns><c>true</c> if the extension was created; otherwise, <c>false</c>.</returns>
    Task<bool> CreateExtensionIfNotExistsAsync(
        IDbConnection db,
        DmPostgreSqlExtension extension,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    );

    /// <summary>
    /// Creates an extension, and the extensions that it needs.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="extensionName">The name of the extension.</param>
    /// <param name="schemaName">The schema for its types and functions. Null is the default schema.</param>
    /// <param name="version">The version. Null is the one that PostgreSQL chooses.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns><c>true</c> if the extension was created; otherwise, <c>false</c>.</returns>
    Task<bool> CreateExtensionIfNotExistsAsync(
        IDbConnection db,
        string extensionName,
        string? schemaName = null,
        string? version = null,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    );

    /// <summary>
    /// Moves an extension to another schema, or updates it to another version. What is null stays as it is.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="extension">The extension as it should be.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns><c>true</c> if the extension exists; otherwise, <c>false</c>.</returns>
    Task<bool> AlterExtensionIfExistsAsync(
        IDbConnection db,
        DmPostgreSqlExtension extension,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    );

    /// <summary>
    /// Drops an extension. PostgreSQL refuses while something uses it.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="extensionName">The name of the extension.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns><c>true</c> if the extension was dropped; otherwise, <c>false</c>.</returns>
    Task<bool> DropExtensionIfExistsAsync(
        IDbConnection db,
        string extensionName,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    );

    /// <summary>
    /// Checks whether a materialized view exists.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="schemaName">The schema of the view, or null for the default schema.</param>
    /// <param name="viewName">The name of the view.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns><c>true</c> if it exists; otherwise, <c>false</c>.</returns>
    Task<bool> DoesMaterializedViewExistAsync(
        IDbConnection db,
        string? schemaName,
        string viewName,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    );

    /// <summary>
    /// Creates a materialized view and its indexes, if the view does not exist.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="view">The view.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns><c>true</c> if the view was created; otherwise, <c>false</c>.</returns>
    Task<bool> CreateMaterializedViewIfNotExistsAsync(
        IDbConnection db,
        DmPostgreSqlMaterializedView view,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    );

    /// <summary>
    /// Creates a materialized view and its indexes, if the view does not exist.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="schemaName">The schema of the view, or null for the default schema.</param>
    /// <param name="viewName">The name of the view.</param>
    /// <param name="definition">The query. <c>{schema}</c> stands for the schema of the view.</param>
    /// <param name="indexes">The indexes. A refresh with <c>CONCURRENTLY</c> needs a unique one.</param>
    /// <param name="isPopulated">Whether the view gets its rows now. Without them, it cannot be queried before a refresh.</param>
    /// <param name="options">The storage options, such as <c>fillfactor=70</c>.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns><c>true</c> if the view was created; otherwise, <c>false</c>.</returns>
    Task<bool> CreateMaterializedViewIfNotExistsAsync(
        IDbConnection db,
        string? schemaName,
        string viewName,
        string definition,
        IEnumerable<DmIndex>? indexes = null,
        bool isPopulated = true,
        IEnumerable<string>? options = null,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    );

    /// <summary>
    /// Gets a materialized view with its indexes.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="schemaName">The schema of the view, or null for the default schema.</param>
    /// <param name="viewName">The name of the view.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The view, or null when it does not exist.</returns>
    Task<DmPostgreSqlMaterializedView?> GetMaterializedViewAsync(
        IDbConnection db,
        string? schemaName,
        string viewName,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    );

    /// <summary>
    /// Gets the names of the materialized views of a schema.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="schemaName">The schema, or null for the default schema.</param>
    /// <param name="viewNameFilter">A name, which can have <c>*</c> and <c>?</c>.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The names.</returns>
    Task<List<string>> GetMaterializedViewNamesAsync(
        IDbConnection db,
        string? schemaName,
        string? viewNameFilter = null,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    );

    /// <summary>
    /// Gets the materialized views of a schema with their indexes.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="schemaName">The schema, or null for the default schema.</param>
    /// <param name="viewNameFilter">A name, which can have <c>*</c> and <c>?</c>.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The views.</returns>
    Task<List<DmPostgreSqlMaterializedView>> GetMaterializedViewsAsync(
        IDbConnection db,
        string? schemaName,
        string? viewNameFilter = null,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    );

    /// <summary>
    /// Changes a materialized view. PostgreSQL cannot replace one, so it is dropped and created again, with its permissions and the indexes that the model does not have.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="view">The view.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns><c>true</c> if the view exists and was changed; otherwise, <c>false</c>.</returns>
    Task<bool> UpdateMaterializedViewIfExistsAsync(
        IDbConnection db,
        DmPostgreSqlMaterializedView view,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    );

    /// <summary>
    /// Changes the query of a materialized view, which keeps its indexes, options and permissions.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="schemaName">The schema of the view, or null for the default schema.</param>
    /// <param name="viewName">The name of the view.</param>
    /// <param name="definition">The query. <c>{schema}</c> stands for the schema of the view.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns><c>true</c> if the view exists and was changed; otherwise, <c>false</c>.</returns>
    Task<bool> UpdateMaterializedViewIfExistsAsync(
        IDbConnection db,
        string? schemaName,
        string viewName,
        string definition,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    );

    /// <summary>
    /// Runs the query of a materialized view again, and stores its result.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="schemaName">The schema of the view, or null for the default schema.</param>
    /// <param name="viewName">The name of the view.</param>
    /// <param name="isConcurrent">Whether others can read the view during the refresh. This needs a unique index without a condition.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns><c>true</c> if the view exists and was refreshed; otherwise, <c>false</c>.</returns>
    Task<bool> RefreshMaterializedViewIfExistsAsync(
        IDbConnection db,
        string? schemaName,
        string viewName,
        bool isConcurrent = false,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    );

    /// <summary>
    /// Renames a materialized view. Its indexes keep their names.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="schemaName">The schema of the view, or null for the default schema.</param>
    /// <param name="viewName">The name of the view.</param>
    /// <param name="newViewName">The new name.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns><c>true</c> if the view was renamed; otherwise, <c>false</c>.</returns>
    Task<bool> RenameMaterializedViewIfExistsAsync(
        IDbConnection db,
        string? schemaName,
        string viewName,
        string newViewName,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    );

    /// <summary>
    /// Drops a materialized view and its indexes. PostgreSQL refuses while another view uses it.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="schemaName">The schema of the view, or null for the default schema.</param>
    /// <param name="viewName">The name of the view.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns><c>true</c> if the view was dropped; otherwise, <c>false</c>.</returns>
    Task<bool> DropMaterializedViewIfExistsAsync(
        IDbConnection db,
        string? schemaName,
        string viewName,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    );
}

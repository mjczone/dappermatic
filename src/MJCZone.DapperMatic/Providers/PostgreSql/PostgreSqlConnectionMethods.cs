using System.Data;
using MJCZone.DapperMatic.Models;

namespace MJCZone.DapperMatic.Providers.PostgreSql;

/// <summary>
/// What only PostgreSQL can do, for one connection. Get it with <c>db.PostgreSql()</c>.
/// </summary>
public sealed class PostgreSqlConnectionMethods
{
    private readonly IDbConnection _db;
    private readonly IPostgreSqlMethods _methods;

    /// <summary>
    /// Initializes a new instance of the <see cref="PostgreSqlConnectionMethods"/> class.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="methods">The PostgreSQL methods.</param>
    internal PostgreSqlConnectionMethods(IDbConnection db, IPostgreSqlMethods methods)
    {
        _db = db;
        _methods = methods;
    }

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
    public Task<List<DmPostgreSqlPolicy>> GetPoliciesAsync(
        string? schemaName,
        string tableName,
        string? policyNameFilter = null,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    ) => _methods.GetPoliciesAsync(_db, schemaName, tableName, policyNameFilter, tx, cancellationToken);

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
    /// <param name="isForced">Whether the policies also apply to the owner of the table.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns><c>true</c> if anything changed; otherwise, <c>false</c>.</returns>
    public Task<bool> SetRowSecurityAsync<T>(
        bool isEnabled,
        bool isForced = false,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    ) => SetRowSecurityAsync(typeof(T), isEnabled, isForced, tx, cancellationToken);

    /// <summary>
    /// Turns row-level security on or off for a table.
    /// </summary>
    /// <param name="type">The type representing the table.</param>
    /// <param name="isEnabled">Whether the policies apply. When this is <c>false</c>, every role with permissions on the table sees every row.</param>
    /// <param name="isForced">Whether the policies also apply to the owner of the table.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns><c>true</c> if anything changed; otherwise, <c>false</c>.</returns>
    public Task<bool> SetRowSecurityAsync(
        Type type,
        bool isEnabled,
        bool isForced = false,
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
    /// <param name="isForced">Whether the policies also apply to the owner of the table.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns><c>true</c> if anything changed; otherwise, <c>false</c>.</returns>
    public Task<bool> SetRowSecurityAsync(
        string? schemaName,
        string tableName,
        bool isEnabled,
        bool isForced = false,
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
}

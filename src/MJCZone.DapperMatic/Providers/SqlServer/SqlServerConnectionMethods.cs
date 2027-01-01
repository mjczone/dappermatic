using System.Data;
using System.Runtime.CompilerServices;
using MJCZone.DapperMatic.Models;
using MJCZone.DapperMatic.Providers.Base;

namespace MJCZone.DapperMatic.Providers.SqlServer;

/// <summary>
/// What only SQL Server can do, for one connection. Get it with <c>db.SqlServer()</c>.
/// </summary>
public sealed class SqlServerConnectionMethods : DatabaseConnectionMethodsWithFunctions<DmSqlServerTrigger, DmSqlServerFunction>
{
    private readonly IDbConnection _db;
    private readonly ISqlServerMethods _methods;

    /// <summary>
    /// Initializes a new instance of the <see cref="SqlServerConnectionMethods"/> class.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="methods">The SQL Server methods.</param>
    internal SqlServerConnectionMethods(IDbConnection db, ISqlServerMethods methods)
        : base(db, methods)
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
    /// <returns>The policies. A condition that DapperMatic did not create is the call of its function.</returns>
    public Task<List<DmSqlServerPolicy>> GetPoliciesAsync<T>(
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
    /// <returns>The policies. A condition that DapperMatic did not create is the call of its function.</returns>
    public Task<List<DmSqlServerPolicy>> GetPoliciesAsync(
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
    /// <returns>The policies. A condition that DapperMatic did not create is the call of its function.</returns>
    // Ahead of the (Type, filter) overload, so that GetPoliciesAsync(null, "table") is this one
    [OverloadResolutionPriority(1)]
    public Task<List<DmSqlServerPolicy>> GetPoliciesAsync(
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
    /// <returns>The policy, or null if it does not exist. A condition that DapperMatic did not create is the call of its function.</returns>
    public Task<DmSqlServerPolicy?> GetPolicyAsync<T>(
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
    /// <returns>The policy, or null if it does not exist. A condition that DapperMatic did not create is the call of its function.</returns>
    public Task<DmSqlServerPolicy?> GetPolicyAsync(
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
    /// <returns>The policy, or null if it does not exist. A condition that DapperMatic did not create is the call of its function.</returns>
    public Task<DmSqlServerPolicy?> GetPolicyAsync(
        string? schemaName,
        string tableName,
        string policyName,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    ) => _methods.GetPolicyAsync(_db, schemaName, tableName, policyName, tx, cancellationToken);

    /// <summary>
    /// Creates a policy, and a function for each condition.
    /// </summary>
    /// <typeparam name="T">The type representing the table.</typeparam>
    /// <param name="policy">The policy.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns><c>true</c> if the policy was created; otherwise, <c>false</c>.</returns>
    public Task<bool> CreatePolicyIfNotExistsAsync<T>(
        DmSqlServerPolicy policy,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    ) => CreatePolicyIfNotExistsAsync(typeof(T), policy, tx, cancellationToken);

    /// <summary>
    /// Creates a policy, and a function for each condition.
    /// </summary>
    /// <param name="type">The type representing the table.</param>
    /// <param name="policy">The policy.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns><c>true</c> if the policy was created; otherwise, <c>false</c>.</returns>
    public Task<bool> CreatePolicyIfNotExistsAsync(
        Type type,
        DmSqlServerPolicy policy,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        var (schemaName, tableName) = DmTableFactory.GetTableName(type);
        return CreatePolicyIfNotExistsAsync(schemaName, tableName, policy, tx, cancellationToken);
    }

    /// <summary>
    /// Creates a policy, and a function for each condition.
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
        DmSqlServerPolicy policy,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    ) => _methods.CreatePolicyIfNotExistsAsync(_db, schemaName, tableName, policy, tx, cancellationToken);

    /// <summary>
    /// Creates a policy, and a function for each condition.
    /// </summary>
    /// <typeparam name="T">The type representing the table.</typeparam>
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
    public Task<bool> CreatePolicyIfNotExistsAsync<T>(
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
    ) => CreatePolicyIfNotExistsAsync(typeof(T), policyName, filter, block, blockInsert, blockUpdate, blockUpdateBefore, blockDelete, isEnabled, tx, cancellationToken);

    /// <summary>
    /// Creates a policy, and a function for each condition.
    /// </summary>
    /// <param name="type">The type representing the table.</param>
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
    public Task<bool> CreatePolicyIfNotExistsAsync(
        Type type,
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
    )
    {
        var (schemaName, tableName) = DmTableFactory.GetTableName(type);
        return CreatePolicyIfNotExistsAsync(schemaName, tableName, policyName, filter, block, blockInsert, blockUpdate, blockUpdateBefore, blockDelete, isEnabled, tx, cancellationToken);
    }

    /// <summary>
    /// Creates a policy, and a function for each condition.
    /// </summary>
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
    public Task<bool> CreatePolicyIfNotExistsAsync(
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
    ) => _methods.CreatePolicyIfNotExistsAsync(_db, schemaName, tableName, policyName, filter, block, blockInsert, blockUpdate, blockUpdateBefore, blockDelete, isEnabled, tx, cancellationToken);

    /// <summary>
    /// Changes the policy with the same name. It is dropped and created again, in one transaction.
    /// </summary>
    /// <typeparam name="T">The type representing the table.</typeparam>
    /// <param name="policy">The policy as it should be.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns><c>true</c> if the policy exists; otherwise, <c>false</c>.</returns>
    public Task<bool> AlterPolicyIfExistsAsync<T>(
        DmSqlServerPolicy policy,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    ) => AlterPolicyIfExistsAsync(typeof(T), policy, tx, cancellationToken);

    /// <summary>
    /// Changes the policy with the same name. It is dropped and created again, in one transaction.
    /// </summary>
    /// <param name="type">The type representing the table.</param>
    /// <param name="policy">The policy as it should be.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns><c>true</c> if the policy exists; otherwise, <c>false</c>.</returns>
    public Task<bool> AlterPolicyIfExistsAsync(
        Type type,
        DmSqlServerPolicy policy,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        var (schemaName, tableName) = DmTableFactory.GetTableName(type);
        return AlterPolicyIfExistsAsync(schemaName, tableName, policy, tx, cancellationToken);
    }

    /// <summary>
    /// Changes the policy with the same name. It is dropped and created again, in one transaction.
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
        DmSqlServerPolicy policy,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    ) => _methods.AlterPolicyIfExistsAsync(_db, schemaName, tableName, policy, tx, cancellationToken);

    /// <summary>
    /// Turns a policy on or off. While it is off, everyone with permissions on the table sees every row.
    /// </summary>
    /// <typeparam name="T">The type representing the table.</typeparam>
    /// <param name="policyName">The name of the policy.</param>
    /// <param name="isEnabled">Whether SQL Server applies the policy.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns><c>true</c> if the policy exists; otherwise, <c>false</c>.</returns>
    public Task<bool> SetPolicyEnabledIfExistsAsync<T>(
        string policyName,
        bool isEnabled,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    ) => SetPolicyEnabledIfExistsAsync(typeof(T), policyName, isEnabled, tx, cancellationToken);

    /// <summary>
    /// Turns a policy on or off. While it is off, everyone with permissions on the table sees every row.
    /// </summary>
    /// <param name="type">The type representing the table.</param>
    /// <param name="policyName">The name of the policy.</param>
    /// <param name="isEnabled">Whether SQL Server applies the policy.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns><c>true</c> if the policy exists; otherwise, <c>false</c>.</returns>
    public Task<bool> SetPolicyEnabledIfExistsAsync(
        Type type,
        string policyName,
        bool isEnabled,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        var (schemaName, tableName) = DmTableFactory.GetTableName(type);
        return SetPolicyEnabledIfExistsAsync(schemaName, tableName, policyName, isEnabled, tx, cancellationToken);
    }

    /// <summary>
    /// Turns a policy on or off. While it is off, everyone with permissions on the table sees every row.
    /// </summary>
    /// <param name="schemaName">The schema name.</param>
    /// <param name="tableName">The table name.</param>
    /// <param name="policyName">The name of the policy.</param>
    /// <param name="isEnabled">Whether SQL Server applies the policy.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns><c>true</c> if the policy exists; otherwise, <c>false</c>.</returns>
    public Task<bool> SetPolicyEnabledIfExistsAsync(
        string? schemaName,
        string tableName,
        string policyName,
        bool isEnabled,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    ) => _methods.SetPolicyEnabledIfExistsAsync(_db, schemaName, tableName, policyName, isEnabled, tx, cancellationToken);

    /// <summary>
    /// Renames a policy, and the functions that DapperMatic created for it.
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
    /// Renames a policy, and the functions that DapperMatic created for it.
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
    /// Renames a policy, and the functions that DapperMatic created for it.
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
    /// Drops a policy, and the functions that DapperMatic created for it. Everyone with permissions on the table then sees every row.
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
    /// Drops a policy, and the functions that DapperMatic created for it. Everyone with permissions on the table then sees every row.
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
    /// Drops a policy, and the functions that DapperMatic created for it. Everyone with permissions on the table then sees every row.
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
    /// Gives a role or user permissions on a table. This takes the place of a denial.
    /// </summary>
    /// <typeparam name="T">The type representing the table.</typeparam>
    /// <param name="role">The role or user, or <c>public</c> for everyone.</param>
    /// <param name="privileges">The permissions.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns><c>true</c> if the role was missing any of them; otherwise, <c>false</c>.</returns>
    public Task<bool> GrantAsync<T>(
        string role,
        DmSqlServerTablePrivileges privileges,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    ) => GrantAsync(typeof(T), role, privileges, tx, cancellationToken);

    /// <summary>
    /// Gives a role or user permissions on a table. This takes the place of a denial.
    /// </summary>
    /// <param name="type">The type representing the table.</param>
    /// <param name="role">The role or user, or <c>public</c> for everyone.</param>
    /// <param name="privileges">The permissions.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns><c>true</c> if the role was missing any of them; otherwise, <c>false</c>.</returns>
    public Task<bool> GrantAsync(
        Type type,
        string role,
        DmSqlServerTablePrivileges privileges,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        var (schemaName, tableName) = DmTableFactory.GetTableName(type);
        return GrantAsync(schemaName, tableName, role, privileges, tx, cancellationToken);
    }

    /// <summary>
    /// Gives a role or user permissions on a table. This takes the place of a denial.
    /// </summary>
    /// <param name="schemaName">The schema name.</param>
    /// <param name="tableName">The table name.</param>
    /// <param name="role">The role or user, or <c>public</c> for everyone.</param>
    /// <param name="privileges">The permissions.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns><c>true</c> if the role was missing any of them; otherwise, <c>false</c>.</returns>
    public Task<bool> GrantAsync(
        string? schemaName,
        string tableName,
        string role,
        DmSqlServerTablePrivileges privileges,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    ) => _methods.GrantAsync(_db, schemaName, tableName, role, privileges, tx, cancellationToken);

    /// <summary>
    /// Checks whether a role or user was given permissions on a table. Permissions through another role do not count.
    /// </summary>
    /// <typeparam name="T">The type representing the table.</typeparam>
    /// <param name="role">The role or user, or <c>public</c> for everyone.</param>
    /// <param name="privileges">The permissions.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns><c>true</c> if the role has all of the permissions; otherwise, <c>false</c>.</returns>
    public Task<bool> DoesGrantExistAsync<T>(
        string role,
        DmSqlServerTablePrivileges privileges,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    ) => DoesGrantExistAsync(typeof(T), role, privileges, tx, cancellationToken);

    /// <summary>
    /// Checks whether a role or user was given permissions on a table. Permissions through another role do not count.
    /// </summary>
    /// <param name="type">The type representing the table.</param>
    /// <param name="role">The role or user, or <c>public</c> for everyone.</param>
    /// <param name="privileges">The permissions.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns><c>true</c> if the role has all of the permissions; otherwise, <c>false</c>.</returns>
    public Task<bool> DoesGrantExistAsync(
        Type type,
        string role,
        DmSqlServerTablePrivileges privileges,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        var (schemaName, tableName) = DmTableFactory.GetTableName(type);
        return DoesGrantExistAsync(schemaName, tableName, role, privileges, tx, cancellationToken);
    }

    /// <summary>
    /// Checks whether a role or user was given permissions on a table. Permissions through another role do not count.
    /// </summary>
    /// <param name="schemaName">The schema name.</param>
    /// <param name="tableName">The table name.</param>
    /// <param name="role">The role or user, or <c>public</c> for everyone.</param>
    /// <param name="privileges">The permissions.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns><c>true</c> if the role has all of the permissions; otherwise, <c>false</c>.</returns>
    public Task<bool> DoesGrantExistAsync(
        string? schemaName,
        string tableName,
        string role,
        DmSqlServerTablePrivileges privileges,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    ) => _methods.DoesGrantExistAsync(_db, schemaName, tableName, role, privileges, tx, cancellationToken);

    /// <summary>
    /// Gets the permissions that a role or user was given on a table.
    /// </summary>
    /// <typeparam name="T">The type representing the table.</typeparam>
    /// <param name="role">The role or user, or <c>public</c> for everyone.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The permissions, or null if the role has none.</returns>
    public Task<DmSqlServerGrant?> GetGrantAsync<T>(
        string role,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    ) => GetGrantAsync(typeof(T), role, tx, cancellationToken);

    /// <summary>
    /// Gets the permissions that a role or user was given on a table.
    /// </summary>
    /// <param name="type">The type representing the table.</param>
    /// <param name="role">The role or user, or <c>public</c> for everyone.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The permissions, or null if the role has none.</returns>
    public Task<DmSqlServerGrant?> GetGrantAsync(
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
    /// Gets the permissions that a role or user was given on a table.
    /// </summary>
    /// <param name="schemaName">The schema name.</param>
    /// <param name="tableName">The table name.</param>
    /// <param name="role">The role or user, or <c>public</c> for everyone.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The permissions, or null if the role has none.</returns>
    public Task<DmSqlServerGrant?> GetGrantAsync(
        string? schemaName,
        string tableName,
        string role,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    ) => _methods.GetGrantAsync(_db, schemaName, tableName, role, tx, cancellationToken);

    /// <summary>
    /// Gets the permissions that were given on a table.
    /// </summary>
    /// <typeparam name="T">The type representing the table.</typeparam>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The permissions of each role and user that has any.</returns>
    public Task<List<DmSqlServerGrant>> GetGrantsAsync<T>(
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    ) => GetGrantsAsync(typeof(T), tx, cancellationToken);

    /// <summary>
    /// Gets the permissions that were given on a table.
    /// </summary>
    /// <param name="type">The type representing the table.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The permissions of each role and user that has any.</returns>
    public Task<List<DmSqlServerGrant>> GetGrantsAsync(
        Type type,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        var (schemaName, tableName) = DmTableFactory.GetTableName(type);
        return GetGrantsAsync(schemaName, tableName, tx, cancellationToken);
    }

    /// <summary>
    /// Gets the permissions that were given on a table.
    /// </summary>
    /// <param name="schemaName">The schema name.</param>
    /// <param name="tableName">The table name.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The permissions of each role and user that has any.</returns>
    public Task<List<DmSqlServerGrant>> GetGrantsAsync(
        string? schemaName,
        string tableName,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    ) => _methods.GetGrantsAsync(_db, schemaName, tableName, tx, cancellationToken);

    /// <summary>
    /// Denies a role or user permissions on a table. A denial counts for more than any permission.
    /// </summary>
    /// <typeparam name="T">The type representing the table.</typeparam>
    /// <param name="role">The role or user, or <c>public</c> for everyone.</param>
    /// <param name="privileges">The permissions.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns><c>true</c> if any of them was not denied yet; otherwise, <c>false</c>.</returns>
    public Task<bool> DenyAsync<T>(
        string role,
        DmSqlServerTablePrivileges privileges,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    ) => DenyAsync(typeof(T), role, privileges, tx, cancellationToken);

    /// <summary>
    /// Denies a role or user permissions on a table. A denial counts for more than any permission.
    /// </summary>
    /// <param name="type">The type representing the table.</param>
    /// <param name="role">The role or user, or <c>public</c> for everyone.</param>
    /// <param name="privileges">The permissions.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns><c>true</c> if any of them was not denied yet; otherwise, <c>false</c>.</returns>
    public Task<bool> DenyAsync(
        Type type,
        string role,
        DmSqlServerTablePrivileges privileges,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        var (schemaName, tableName) = DmTableFactory.GetTableName(type);
        return DenyAsync(schemaName, tableName, role, privileges, tx, cancellationToken);
    }

    /// <summary>
    /// Denies a role or user permissions on a table. A denial counts for more than any permission.
    /// </summary>
    /// <param name="schemaName">The schema name.</param>
    /// <param name="tableName">The table name.</param>
    /// <param name="role">The role or user, or <c>public</c> for everyone.</param>
    /// <param name="privileges">The permissions.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns><c>true</c> if any of them was not denied yet; otherwise, <c>false</c>.</returns>
    public Task<bool> DenyAsync(
        string? schemaName,
        string tableName,
        string role,
        DmSqlServerTablePrivileges privileges,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    ) => _methods.DenyAsync(_db, schemaName, tableName, role, privileges, tx, cancellationToken);

    /// <summary>
    /// Checks whether a role or user is denied permissions on a table.
    /// </summary>
    /// <typeparam name="T">The type representing the table.</typeparam>
    /// <param name="role">The role or user, or <c>public</c> for everyone.</param>
    /// <param name="privileges">The permissions.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns><c>true</c> if all of the permissions are denied; otherwise, <c>false</c>.</returns>
    public Task<bool> DoesDenialExistAsync<T>(
        string role,
        DmSqlServerTablePrivileges privileges,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    ) => DoesDenialExistAsync(typeof(T), role, privileges, tx, cancellationToken);

    /// <summary>
    /// Checks whether a role or user is denied permissions on a table.
    /// </summary>
    /// <param name="type">The type representing the table.</param>
    /// <param name="role">The role or user, or <c>public</c> for everyone.</param>
    /// <param name="privileges">The permissions.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns><c>true</c> if all of the permissions are denied; otherwise, <c>false</c>.</returns>
    public Task<bool> DoesDenialExistAsync(
        Type type,
        string role,
        DmSqlServerTablePrivileges privileges,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        var (schemaName, tableName) = DmTableFactory.GetTableName(type);
        return DoesDenialExistAsync(schemaName, tableName, role, privileges, tx, cancellationToken);
    }

    /// <summary>
    /// Checks whether a role or user is denied permissions on a table.
    /// </summary>
    /// <param name="schemaName">The schema name.</param>
    /// <param name="tableName">The table name.</param>
    /// <param name="role">The role or user, or <c>public</c> for everyone.</param>
    /// <param name="privileges">The permissions.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns><c>true</c> if all of the permissions are denied; otherwise, <c>false</c>.</returns>
    public Task<bool> DoesDenialExistAsync(
        string? schemaName,
        string tableName,
        string role,
        DmSqlServerTablePrivileges privileges,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    ) => _methods.DoesDenialExistAsync(_db, schemaName, tableName, role, privileges, tx, cancellationToken);

    /// <summary>
    /// Gets the permissions that a role or user is denied on a table.
    /// </summary>
    /// <typeparam name="T">The type representing the table.</typeparam>
    /// <param name="role">The role or user, or <c>public</c> for everyone.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The denied permissions, or null if there are none.</returns>
    public Task<DmSqlServerGrant?> GetDenialAsync<T>(
        string role,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    ) => GetDenialAsync(typeof(T), role, tx, cancellationToken);

    /// <summary>
    /// Gets the permissions that a role or user is denied on a table.
    /// </summary>
    /// <param name="type">The type representing the table.</param>
    /// <param name="role">The role or user, or <c>public</c> for everyone.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The denied permissions, or null if there are none.</returns>
    public Task<DmSqlServerGrant?> GetDenialAsync(
        Type type,
        string role,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        var (schemaName, tableName) = DmTableFactory.GetTableName(type);
        return GetDenialAsync(schemaName, tableName, role, tx, cancellationToken);
    }

    /// <summary>
    /// Gets the permissions that a role or user is denied on a table.
    /// </summary>
    /// <param name="schemaName">The schema name.</param>
    /// <param name="tableName">The table name.</param>
    /// <param name="role">The role or user, or <c>public</c> for everyone.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The denied permissions, or null if there are none.</returns>
    public Task<DmSqlServerGrant?> GetDenialAsync(
        string? schemaName,
        string tableName,
        string role,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    ) => _methods.GetDenialAsync(_db, schemaName, tableName, role, tx, cancellationToken);

    /// <summary>
    /// Gets the permissions that are denied on a table.
    /// </summary>
    /// <typeparam name="T">The type representing the table.</typeparam>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The denied permissions of each role and user that has any.</returns>
    public Task<List<DmSqlServerGrant>> GetDenialsAsync<T>(
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    ) => GetDenialsAsync(typeof(T), tx, cancellationToken);

    /// <summary>
    /// Gets the permissions that are denied on a table.
    /// </summary>
    /// <param name="type">The type representing the table.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The denied permissions of each role and user that has any.</returns>
    public Task<List<DmSqlServerGrant>> GetDenialsAsync(
        Type type,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        var (schemaName, tableName) = DmTableFactory.GetTableName(type);
        return GetDenialsAsync(schemaName, tableName, tx, cancellationToken);
    }

    /// <summary>
    /// Gets the permissions that are denied on a table.
    /// </summary>
    /// <param name="schemaName">The schema name.</param>
    /// <param name="tableName">The table name.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The denied permissions of each role and user that has any.</returns>
    public Task<List<DmSqlServerGrant>> GetDenialsAsync(
        string? schemaName,
        string tableName,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    ) => _methods.GetDenialsAsync(_db, schemaName, tableName, tx, cancellationToken);

    /// <summary>
    /// Takes permissions, or their denial, on a table away from a role or user.
    /// </summary>
    /// <typeparam name="T">The type representing the table.</typeparam>
    /// <param name="role">The role or user, or <c>public</c> for everyone.</param>
    /// <param name="privileges">The permissions.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns><c>true</c> if the role had any of them; otherwise, <c>false</c>.</returns>
    public Task<bool> RevokeAsync<T>(
        string role,
        DmSqlServerTablePrivileges privileges,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    ) => RevokeAsync(typeof(T), role, privileges, tx, cancellationToken);

    /// <summary>
    /// Takes permissions, or their denial, on a table away from a role or user.
    /// </summary>
    /// <param name="type">The type representing the table.</param>
    /// <param name="role">The role or user, or <c>public</c> for everyone.</param>
    /// <param name="privileges">The permissions.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns><c>true</c> if the role had any of them; otherwise, <c>false</c>.</returns>
    public Task<bool> RevokeAsync(
        Type type,
        string role,
        DmSqlServerTablePrivileges privileges,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        var (schemaName, tableName) = DmTableFactory.GetTableName(type);
        return RevokeAsync(schemaName, tableName, role, privileges, tx, cancellationToken);
    }

    /// <summary>
    /// Takes permissions, or their denial, on a table away from a role or user.
    /// </summary>
    /// <param name="schemaName">The schema name.</param>
    /// <param name="tableName">The table name.</param>
    /// <param name="role">The role or user, or <c>public</c> for everyone.</param>
    /// <param name="privileges">The permissions.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns><c>true</c> if the role had any of them; otherwise, <c>false</c>.</returns>
    public Task<bool> RevokeAsync(
        string? schemaName,
        string tableName,
        string role,
        DmSqlServerTablePrivileges privileges,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    ) => _methods.RevokeAsync(_db, schemaName, tableName, role, privileges, tx, cancellationToken);

    /// <summary>
    /// Checks whether the database has a role.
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
    public Task<DmSqlServerRole?> GetRoleAsync(
        string roleName,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    ) => _methods.GetRoleAsync(_db, roleName, tx, cancellationToken);

    /// <summary>
    /// Gets the roles of the database, without those that SQL Server has itself.
    /// </summary>
    /// <param name="roleNameFilter">An optional filter, where <c>*</c> matches any text.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The roles.</returns>
    public Task<List<DmSqlServerRole>> GetRolesAsync(
        string? roleNameFilter = null,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    ) => _methods.GetRolesAsync(_db, roleNameFilter, tx, cancellationToken);

    /// <summary>
    /// Gets the names of the roles of the database, without those that SQL Server has itself.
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
        DmSqlServerRole role,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    ) => _methods.CreateRoleIfNotExistsAsync(_db, role, tx, cancellationToken);

    /// <summary>
    /// Creates a role.
    /// </summary>
    /// <param name="roleName">The name of the role.</param>
    /// <param name="owner">The user or role that owns the role.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns><c>true</c> if the role was created; otherwise, <c>false</c>.</returns>
    public Task<bool> CreateRoleIfNotExistsAsync(
        string roleName,
        string? owner = null,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    ) => _methods.CreateRoleIfNotExistsAsync(_db, roleName, owner, tx, cancellationToken);

    /// <summary>
    /// Changes the owner of the role with the same name.
    /// </summary>
    /// <param name="role">The role as it should be.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns><c>true</c> if the role exists; otherwise, <c>false</c>.</returns>
    public Task<bool> AlterRoleIfExistsAsync(
        DmSqlServerRole role,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    ) => _methods.AlterRoleIfExistsAsync(_db, role, tx, cancellationToken);

    /// <summary>
    /// Renames a role. Its permissions and members follow the new name.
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
    /// Drops a role, and removes its members from it first.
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
    /// Checks whether the server has a login.
    /// </summary>
    /// <param name="loginName">The name of the login.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns><c>true</c> if the login exists; otherwise, <c>false</c>.</returns>
    public Task<bool> DoesLoginExistAsync(
        string loginName,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    ) => _methods.DoesLoginExistAsync(_db, loginName, tx, cancellationToken);

    /// <summary>
    /// Gets a login.
    /// </summary>
    /// <param name="loginName">The name of the login.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The login, or null if it does not exist.</returns>
    public Task<DmSqlServerLogin?> GetLoginAsync(
        string loginName,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    ) => _methods.GetLoginAsync(_db, loginName, tx, cancellationToken);

    /// <summary>
    /// Gets the logins of the server, only those with a password, and without those that SQL Server has itself.
    /// </summary>
    /// <param name="loginNameFilter">An optional filter, where <c>*</c> matches any text.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The logins.</returns>
    public Task<List<DmSqlServerLogin>> GetLoginsAsync(
        string? loginNameFilter = null,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    ) => _methods.GetLoginsAsync(_db, loginNameFilter, tx, cancellationToken);

    /// <summary>
    /// Gets the names of the logins of the server, only those with a password, and without those that SQL Server has itself.
    /// </summary>
    /// <param name="loginNameFilter">An optional filter, where <c>*</c> matches any text.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The names.</returns>
    public Task<List<string>> GetLoginNamesAsync(
        string? loginNameFilter = null,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    ) => _methods.GetLoginNamesAsync(_db, loginNameFilter, tx, cancellationToken);

    /// <summary>
    /// Creates a login. It needs a password.
    /// </summary>
    /// <param name="login">The login.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns><c>true</c> if the login was created; otherwise, <c>false</c>.</returns>
    public Task<bool> CreateLoginIfNotExistsAsync(
        DmSqlServerLogin login,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    ) => _methods.CreateLoginIfNotExistsAsync(_db, login, tx, cancellationToken);

    /// <summary>
    /// Creates a login. It needs a password.
    /// </summary>
    /// <param name="loginName">The name of the login.</param>
    /// <param name="password">The password.</param>
    /// <param name="defaultDatabase">The database that a connection starts in when it does not name one.</param>
    /// <param name="isEnabled">Whether the login can connect.</param>
    /// <param name="checksPasswordPolicy">Whether the password must meet the password policy of the server.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns><c>true</c> if the login was created; otherwise, <c>false</c>.</returns>
    public Task<bool> CreateLoginIfNotExistsAsync(
        string loginName,
        string password,
        string? defaultDatabase = null,
        bool isEnabled = true,
        bool checksPasswordPolicy = true,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    ) => _methods.CreateLoginIfNotExistsAsync(_db, loginName, password, defaultDatabase, isEnabled, checksPasswordPolicy, tx, cancellationToken);

    /// <summary>
    /// Changes the login with the same name. Without a password, the login keeps the one it has.
    /// </summary>
    /// <param name="login">The login as it should be.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns><c>true</c> if the login exists; otherwise, <c>false</c>.</returns>
    public Task<bool> AlterLoginIfExistsAsync(
        DmSqlServerLogin login,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    ) => _methods.AlterLoginIfExistsAsync(_db, login, tx, cancellationToken);

    /// <summary>
    /// Renames a login. The users that it connects as follow the new name.
    /// </summary>
    /// <param name="loginName">The name of the login.</param>
    /// <param name="newLoginName">The new name.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns><c>true</c> if the login was renamed; otherwise, <c>false</c>.</returns>
    public Task<bool> RenameLoginIfExistsAsync(
        string loginName,
        string newLoginName,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    ) => _methods.RenameLoginIfExistsAsync(_db, loginName, newLoginName, tx, cancellationToken);

    /// <summary>
    /// Drops a login. The users that it connects as stay, and nothing connects as them any more.
    /// </summary>
    /// <param name="loginName">The name of the login.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns><c>true</c> if the login was dropped; otherwise, <c>false</c>.</returns>
    public Task<bool> DropLoginIfExistsAsync(
        string loginName,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    ) => _methods.DropLoginIfExistsAsync(_db, loginName, tx, cancellationToken);

    /// <summary>
    /// Checks whether the database has a user.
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
    public Task<DmSqlServerUser?> GetUserAsync(
        string userName,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    ) => _methods.GetUserAsync(_db, userName, tx, cancellationToken);

    /// <summary>
    /// Gets the users of the database, without those that SQL Server has itself.
    /// </summary>
    /// <param name="userNameFilter">An optional filter, where <c>*</c> matches any text.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The users.</returns>
    public Task<List<DmSqlServerUser>> GetUsersAsync(
        string? userNameFilter = null,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    ) => _methods.GetUsersAsync(_db, userNameFilter, tx, cancellationToken);

    /// <summary>
    /// Gets the names of the users of the database, without those that SQL Server has itself.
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
    /// Creates a user.
    /// </summary>
    /// <param name="user">The user.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns><c>true</c> if the user was created; otherwise, <c>false</c>.</returns>
    public Task<bool> CreateUserIfNotExistsAsync(
        DmSqlServerUser user,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    ) => _methods.CreateUserIfNotExistsAsync(_db, user, tx, cancellationToken);

    /// <summary>
    /// Creates a user.
    /// </summary>
    /// <param name="userName">The name of the user.</param>
    /// <param name="loginName">The login that connects as this user, or null when none does.</param>
    /// <param name="defaultSchema">The schema of names that a query does not qualify.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns><c>true</c> if the user was created; otherwise, <c>false</c>.</returns>
    public Task<bool> CreateUserIfNotExistsAsync(
        string userName,
        string? loginName = null,
        string? defaultSchema = null,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    ) => _methods.CreateUserIfNotExistsAsync(_db, userName, loginName, defaultSchema, tx, cancellationToken);

    /// <summary>
    /// Changes the login and the default schema of the user with the same name. What is null stays as it is.
    /// </summary>
    /// <param name="user">The user as it should be.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns><c>true</c> if the user exists; otherwise, <c>false</c>.</returns>
    public Task<bool> AlterUserIfExistsAsync(
        DmSqlServerUser user,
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
    /// Drops a user. SQL Server refuses while the user owns anything.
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
    /// Creates a trigger if it does not exist.
    /// </summary>
    /// <typeparam name="T">The type representing the table.</typeparam>
    /// <param name="triggerName">The name of the trigger.</param>
    /// <param name="timing">When the trigger runs.</param>
    /// <param name="events">What the trigger runs for.</param>
    /// <param name="body">The body, in Transact-SQL.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns><c>true</c> if the trigger was created; otherwise, <c>false</c>.</returns>
    public Task<bool> CreateTriggerIfNotExistsAsync<T>(
        string triggerName,
        DmSqlServerTriggerTiming timing,
        DmSqlServerTriggerEvents events,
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
    /// <param name="body">The body, in Transact-SQL.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns><c>true</c> if the trigger was created; otherwise, <c>false</c>.</returns>
    public Task<bool> CreateTriggerIfNotExistsAsync(
        Type type,
        string triggerName,
        DmSqlServerTriggerTiming timing,
        DmSqlServerTriggerEvents events,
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
    /// <param name="body">The body, in Transact-SQL.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns><c>true</c> if the trigger was created; otherwise, <c>false</c>.</returns>
    public Task<bool> CreateTriggerIfNotExistsAsync(
        string? schemaName,
        string tableName,
        string triggerName,
        DmSqlServerTriggerTiming timing,
        DmSqlServerTriggerEvents events,
        string body,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    ) =>
        CreateTriggerIfNotExistsAsync(
            schemaName,
            tableName,
            new DmSqlServerTrigger(triggerName, timing, events, body),
            tx,
            cancellationToken
        );

    /// <summary>
    /// Creates a function if it does not exist.
    /// </summary>
    /// <param name="schemaName">The schema of the function, or null for the default schema.</param>
    /// <param name="functionName">The name of the function.</param>
    /// <param name="returns">The type of the result, such as <c>int</c>. <c>TABLE</c> is for a function that is one query, and <c>@result TABLE (id int)</c> for one with several statements.</param>
    /// <param name="body">The statements of the function, without <c>BEGIN</c> and <c>END</c>. With <c>TABLE</c>, only the query.</param>
    /// <param name="parameters">The parameters as SQL, without the parentheses around them.</param>
    /// <param name="isSchemaBound">Whether SQL Server refuses to change what the function uses.</param>
    /// <param name="returnsNullOnNullInput">Whether the result is null as soon as one argument is null, without running the function.</param>
    /// <param name="executeAs">Whose permissions the function uses: <c>OWNER</c> or the name of a user. The default is the caller.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns><c>true</c> if the function was created; otherwise, <c>false</c>.</returns>
    public Task<bool> CreateFunctionIfNotExistsAsync(
        string? schemaName,
        string functionName,
        string returns,
        string body,
        string? parameters = null,
        bool isSchemaBound = false,
        bool returnsNullOnNullInput = false,
        string? executeAs = null,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    ) =>
        CreateFunctionIfNotExistsAsync(
            new DmSqlServerFunction(
                schemaName,
                functionName,
                returns,
                body,
                parameters,
                isSchemaBound,
                returnsNullOnNullInput,
                executeAs
            ),
            tx,
            cancellationToken
        );
}

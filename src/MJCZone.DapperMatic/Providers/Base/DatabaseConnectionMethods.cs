using System.Data;
using System.Runtime.CompilerServices;
using MJCZone.DapperMatic.Interfaces;
using MJCZone.DapperMatic.Models;

namespace MJCZone.DapperMatic.Providers.Base;

/// <summary>
/// The methods that <c>db.PostgreSql()</c>, <c>db.SqlServer()</c>, <c>db.MySql()</c> and <c>db.Sqlite()</c> have in common. They work in
/// the same way, and take what that database has.
/// </summary>
/// <typeparam name="TTrigger">The triggers of the database.</typeparam>
public abstract class DatabaseConnectionMethods<TTrigger>
    where TTrigger : DmProviderTrigger
{
    private readonly IDbConnection _db;
    private readonly IDatabaseTriggerMethods _methods;

    /// <summary>
    /// Initializes a new instance of the <see cref="DatabaseConnectionMethods{TTrigger}"/> class.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="methods">The methods of the database.</param>
    private protected DatabaseConnectionMethods(IDbConnection db, IDatabaseTriggerMethods methods)
    {
        _db = db;
        _methods = methods;
    }

    /// <summary>
    /// Checks whether a table has a trigger.
    /// </summary>
    /// <typeparam name="T">The type representing the table.</typeparam>
    /// <param name="triggerName">The name of the trigger.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns><c>true</c> if the trigger exists; otherwise, <c>false</c>.</returns>
    public Task<bool> DoesTriggerExistAsync<T>(
        string triggerName,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    ) => DoesTriggerExistAsync(typeof(T), triggerName, tx, cancellationToken);

    /// <summary>
    /// Checks whether a table has a trigger.
    /// </summary>
    /// <param name="type">The type representing the table.</param>
    /// <param name="triggerName">The name of the trigger.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns><c>true</c> if the trigger exists; otherwise, <c>false</c>.</returns>
    public Task<bool> DoesTriggerExistAsync(
        Type type,
        string triggerName,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        var (schemaName, tableName) = DmTableFactory.GetTableName(type);
        return DoesTriggerExistAsync(schemaName, tableName, triggerName, tx, cancellationToken);
    }

    /// <summary>
    /// Checks whether a table has a trigger.
    /// </summary>
    /// <param name="schemaName">The schema name.</param>
    /// <param name="tableName">The table name.</param>
    /// <param name="triggerName">The name of the trigger.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns><c>true</c> if the trigger exists; otherwise, <c>false</c>.</returns>
    public Task<bool> DoesTriggerExistAsync(
        string? schemaName,
        string tableName,
        string triggerName,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    ) => _methods.DoesTriggerExistAsync(_db, schemaName, tableName, triggerName, tx, cancellationToken);

    /// <summary>
    /// Gets a trigger.
    /// </summary>
    /// <typeparam name="T">The type representing the table.</typeparam>
    /// <param name="triggerName">The name of the trigger.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The trigger, or null if it does not exist.</returns>
    public Task<TTrigger?> GetTriggerAsync<T>(
        string triggerName,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    ) => GetTriggerAsync(typeof(T), triggerName, tx, cancellationToken);

    /// <summary>
    /// Gets a trigger.
    /// </summary>
    /// <param name="type">The type representing the table.</param>
    /// <param name="triggerName">The name of the trigger.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The trigger, or null if it does not exist.</returns>
    public Task<TTrigger?> GetTriggerAsync(
        Type type,
        string triggerName,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        var (schemaName, tableName) = DmTableFactory.GetTableName(type);
        return GetTriggerAsync(schemaName, tableName, triggerName, tx, cancellationToken);
    }

    /// <summary>
    /// Gets a trigger.
    /// </summary>
    /// <param name="schemaName">The schema name.</param>
    /// <param name="tableName">The table name.</param>
    /// <param name="triggerName">The name of the trigger.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The trigger, or null if it does not exist.</returns>
    public async Task<TTrigger?> GetTriggerAsync(
        string? schemaName,
        string tableName,
        string triggerName,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    ) =>
        await _methods
            .GetTriggerAsync(_db, schemaName, tableName, triggerName, tx, cancellationToken)
            .ConfigureAwait(false) as TTrigger;

    /// <summary>
    /// Gets the triggers on a table.
    /// </summary>
    /// <typeparam name="T">The type representing the table.</typeparam>
    /// <param name="triggerNameFilter">An optional filter, where <c>*</c> matches any text.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The triggers.</returns>
    public Task<List<TTrigger>> GetTriggersAsync<T>(
        string? triggerNameFilter = null,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    ) => GetTriggersAsync(typeof(T), triggerNameFilter, tx, cancellationToken);

    /// <summary>
    /// Gets the triggers on a table.
    /// </summary>
    /// <param name="type">The type representing the table.</param>
    /// <param name="triggerNameFilter">An optional filter, where <c>*</c> matches any text.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The triggers.</returns>
    public Task<List<TTrigger>> GetTriggersAsync(
        Type type,
        string? triggerNameFilter = null,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        var (schemaName, tableName) = DmTableFactory.GetTableName(type);
        return GetTriggersAsync(schemaName, tableName, triggerNameFilter, tx, cancellationToken);
    }

    /// <summary>
    /// Gets the triggers on a table.
    /// </summary>
    /// <param name="schemaName">The schema name.</param>
    /// <param name="tableName">The table name.</param>
    /// <param name="triggerNameFilter">An optional filter, where <c>*</c> matches any text.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The triggers.</returns>
    [OverloadResolutionPriority(1)]
    public async Task<List<TTrigger>> GetTriggersAsync(
        string? schemaName,
        string tableName,
        string? triggerNameFilter = null,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    ) =>
        [
            .. (
                await _methods
                    .GetTriggersAsync(_db, schemaName, tableName, triggerNameFilter, tx, cancellationToken)
                    .ConfigureAwait(false)
            ).Cast<TTrigger>(),
        ];

    /// <summary>
    /// Gets the names of the triggers on a table.
    /// </summary>
    /// <typeparam name="T">The type representing the table.</typeparam>
    /// <param name="triggerNameFilter">An optional filter, where <c>*</c> matches any text.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The names, as they are stored.</returns>
    public Task<List<string>> GetTriggerNamesAsync<T>(
        string? triggerNameFilter = null,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    ) => GetTriggerNamesAsync(typeof(T), triggerNameFilter, tx, cancellationToken);

    /// <summary>
    /// Gets the names of the triggers on a table.
    /// </summary>
    /// <param name="type">The type representing the table.</param>
    /// <param name="triggerNameFilter">An optional filter, where <c>*</c> matches any text.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The names, as they are stored.</returns>
    public Task<List<string>> GetTriggerNamesAsync(
        Type type,
        string? triggerNameFilter = null,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        var (schemaName, tableName) = DmTableFactory.GetTableName(type);
        return GetTriggerNamesAsync(schemaName, tableName, triggerNameFilter, tx, cancellationToken);
    }

    /// <summary>
    /// Gets the names of the triggers on a table.
    /// </summary>
    /// <param name="schemaName">The schema name.</param>
    /// <param name="tableName">The table name.</param>
    /// <param name="triggerNameFilter">An optional filter, where <c>*</c> matches any text.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The names, as they are stored.</returns>
    [OverloadResolutionPriority(1)]
    public Task<List<string>> GetTriggerNamesAsync(
        string? schemaName,
        string tableName,
        string? triggerNameFilter = null,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    ) => _methods.GetTriggerNamesAsync(_db, schemaName, tableName, triggerNameFilter, tx, cancellationToken);

    /// <summary>
    /// Creates a trigger if it does not exist.
    /// </summary>
    /// <typeparam name="T">The type representing the table.</typeparam>
    /// <param name="trigger">The trigger.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns><c>true</c> if the trigger was created; otherwise, <c>false</c>.</returns>
    public Task<bool> CreateTriggerIfNotExistsAsync<T>(
        TTrigger trigger,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    ) => CreateTriggerIfNotExistsAsync(typeof(T), trigger, tx, cancellationToken);

    /// <summary>
    /// Creates a trigger if it does not exist.
    /// </summary>
    /// <param name="type">The type representing the table.</param>
    /// <param name="trigger">The trigger.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns><c>true</c> if the trigger was created; otherwise, <c>false</c>.</returns>
    public Task<bool> CreateTriggerIfNotExistsAsync(
        Type type,
        TTrigger trigger,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        var (schemaName, tableName) = DmTableFactory.GetTableName(type);
        return CreateTriggerIfNotExistsAsync(schemaName, tableName, trigger, tx, cancellationToken);
    }

    /// <summary>
    /// Creates a trigger if it does not exist.
    /// </summary>
    /// <param name="schemaName">The schema name.</param>
    /// <param name="tableName">The table name.</param>
    /// <param name="trigger">The trigger.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns><c>true</c> if the trigger was created; otherwise, <c>false</c>.</returns>
    public Task<bool> CreateTriggerIfNotExistsAsync(
        string? schemaName,
        string tableName,
        TTrigger trigger,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    ) => _methods.CreateTriggerIfNotExistsAsync(_db, schemaName, tableName, trigger, tx, cancellationToken);

    /// <summary>
    /// Changes a trigger if it exists.
    /// </summary>
    /// <typeparam name="T">The type representing the table.</typeparam>
    /// <param name="trigger">The trigger, as it should be.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns><c>true</c> if the trigger was changed; otherwise, <c>false</c>.</returns>
    public Task<bool> AlterTriggerIfExistsAsync<T>(
        TTrigger trigger,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    ) => AlterTriggerIfExistsAsync(typeof(T), trigger, tx, cancellationToken);

    /// <summary>
    /// Changes a trigger if it exists.
    /// </summary>
    /// <param name="type">The type representing the table.</param>
    /// <param name="trigger">The trigger, as it should be.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns><c>true</c> if the trigger was changed; otherwise, <c>false</c>.</returns>
    public Task<bool> AlterTriggerIfExistsAsync(
        Type type,
        TTrigger trigger,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        var (schemaName, tableName) = DmTableFactory.GetTableName(type);
        return AlterTriggerIfExistsAsync(schemaName, tableName, trigger, tx, cancellationToken);
    }

    /// <summary>
    /// Changes a trigger if it exists.
    /// </summary>
    /// <param name="schemaName">The schema name.</param>
    /// <param name="tableName">The table name.</param>
    /// <param name="trigger">The trigger, as it should be.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns><c>true</c> if the trigger was changed; otherwise, <c>false</c>.</returns>
    public Task<bool> AlterTriggerIfExistsAsync(
        string? schemaName,
        string tableName,
        TTrigger trigger,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    ) => _methods.AlterTriggerIfExistsAsync(_db, schemaName, tableName, trigger, tx, cancellationToken);

    /// <summary>
    /// Renames a trigger if it exists.
    /// </summary>
    /// <typeparam name="T">The type representing the table.</typeparam>
    /// <param name="triggerName">The name of the trigger.</param>
    /// <param name="newTriggerName">The new name.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns><c>true</c> if the trigger was renamed; otherwise, <c>false</c>.</returns>
    public Task<bool> RenameTriggerIfExistsAsync<T>(
        string triggerName,
        string newTriggerName,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    ) => RenameTriggerIfExistsAsync(typeof(T), triggerName, newTriggerName, tx, cancellationToken);

    /// <summary>
    /// Renames a trigger if it exists.
    /// </summary>
    /// <param name="type">The type representing the table.</param>
    /// <param name="triggerName">The name of the trigger.</param>
    /// <param name="newTriggerName">The new name.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns><c>true</c> if the trigger was renamed; otherwise, <c>false</c>.</returns>
    public Task<bool> RenameTriggerIfExistsAsync(
        Type type,
        string triggerName,
        string newTriggerName,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        var (schemaName, tableName) = DmTableFactory.GetTableName(type);
        return RenameTriggerIfExistsAsync(schemaName, tableName, triggerName, newTriggerName, tx, cancellationToken);
    }

    /// <summary>
    /// Renames a trigger if it exists.
    /// </summary>
    /// <param name="schemaName">The schema name.</param>
    /// <param name="tableName">The table name.</param>
    /// <param name="triggerName">The name of the trigger.</param>
    /// <param name="newTriggerName">The new name.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns><c>true</c> if the trigger was renamed; otherwise, <c>false</c>.</returns>
    public Task<bool> RenameTriggerIfExistsAsync(
        string? schemaName,
        string tableName,
        string triggerName,
        string newTriggerName,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    ) => _methods.RenameTriggerIfExistsAsync(_db, schemaName, tableName, triggerName, newTriggerName, tx, cancellationToken);

    /// <summary>
    /// Drops a trigger if it exists.
    /// </summary>
    /// <typeparam name="T">The type representing the table.</typeparam>
    /// <param name="triggerName">The name of the trigger.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns><c>true</c> if the trigger was dropped; otherwise, <c>false</c>.</returns>
    public Task<bool> DropTriggerIfExistsAsync<T>(
        string triggerName,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    ) => DropTriggerIfExistsAsync(typeof(T), triggerName, tx, cancellationToken);

    /// <summary>
    /// Drops a trigger if it exists.
    /// </summary>
    /// <param name="type">The type representing the table.</param>
    /// <param name="triggerName">The name of the trigger.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns><c>true</c> if the trigger was dropped; otherwise, <c>false</c>.</returns>
    public Task<bool> DropTriggerIfExistsAsync(
        Type type,
        string triggerName,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        var (schemaName, tableName) = DmTableFactory.GetTableName(type);
        return DropTriggerIfExistsAsync(schemaName, tableName, triggerName, tx, cancellationToken);
    }

    /// <summary>
    /// Drops a trigger if it exists.
    /// </summary>
    /// <param name="schemaName">The schema name.</param>
    /// <param name="tableName">The table name.</param>
    /// <param name="triggerName">The name of the trigger.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns><c>true</c> if the trigger was dropped; otherwise, <c>false</c>.</returns>
    public Task<bool> DropTriggerIfExistsAsync(
        string? schemaName,
        string tableName,
        string triggerName,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    ) => _methods.DropTriggerIfExistsAsync(_db, schemaName, tableName, triggerName, tx, cancellationToken);
}

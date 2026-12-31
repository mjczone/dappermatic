using System.Data;
using MJCZone.DapperMatic.Models;

namespace MJCZone.DapperMatic.Interfaces;

/// <summary>
/// Defines the methods for the triggers on a table. Applications use them through <c>db.PostgreSql()</c>, <c>db.SqlServer()</c>,
/// <c>db.MySql()</c> and <c>db.Sqlite()</c>, which take the triggers of that database.
/// </summary>
public interface IDatabaseTriggerMethods
{
    /// <summary>
    /// Checks whether a table has a trigger.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="schemaName">The schema of the table.</param>
    /// <param name="tableName">The name of the table.</param>
    /// <param name="triggerName">The name of the trigger.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns><c>true</c> if the trigger exists; otherwise, <c>false</c>.</returns>
    Task<bool> DoesTriggerExistAsync(
        IDbConnection db,
        string? schemaName,
        string tableName,
        string triggerName,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    );

    /// <summary>
    /// Gets a trigger.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="schemaName">The schema of the table.</param>
    /// <param name="tableName">The name of the table.</param>
    /// <param name="triggerName">The name of the trigger.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The trigger, or null if it does not exist.</returns>
    Task<DmProviderTrigger?> GetTriggerAsync(
        IDbConnection db,
        string? schemaName,
        string tableName,
        string triggerName,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    );

    /// <summary>
    /// Gets the triggers on a table.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="schemaName">The schema of the table.</param>
    /// <param name="tableName">The name of the table.</param>
    /// <param name="triggerNameFilter">An optional filter, where <c>*</c> matches any text.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The triggers.</returns>
    Task<List<DmProviderTrigger>> GetTriggersAsync(
        IDbConnection db,
        string? schemaName,
        string tableName,
        string? triggerNameFilter = null,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    );

    /// <summary>
    /// Gets the names of the triggers on a table.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="schemaName">The schema of the table.</param>
    /// <param name="tableName">The name of the table.</param>
    /// <param name="triggerNameFilter">An optional filter, where <c>*</c> matches any text.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The names, as they are stored.</returns>
    Task<List<string>> GetTriggerNamesAsync(
        IDbConnection db,
        string? schemaName,
        string tableName,
        string? triggerNameFilter = null,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    );

    /// <summary>
    /// Creates a trigger if it does not exist.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="schemaName">The schema of the table.</param>
    /// <param name="tableName">The name of the table.</param>
    /// <param name="trigger">The trigger.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns><c>true</c> if the trigger was created; otherwise, <c>false</c>.</returns>
    Task<bool> CreateTriggerIfNotExistsAsync(
        IDbConnection db,
        string? schemaName,
        string tableName,
        DmProviderTrigger trigger,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    );

    /// <summary>
    /// Changes a trigger if it exists.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="schemaName">The schema of the table.</param>
    /// <param name="tableName">The name of the table.</param>
    /// <param name="trigger">The trigger, as it should be.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns><c>true</c> if the trigger was changed; otherwise, <c>false</c>.</returns>
    Task<bool> AlterTriggerIfExistsAsync(
        IDbConnection db,
        string? schemaName,
        string tableName,
        DmProviderTrigger trigger,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    );

    /// <summary>
    /// Renames a trigger if it exists.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="schemaName">The schema of the table.</param>
    /// <param name="tableName">The name of the table.</param>
    /// <param name="triggerName">The name of the trigger.</param>
    /// <param name="newTriggerName">The new name.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns><c>true</c> if the trigger was renamed; otherwise, <c>false</c>.</returns>
    Task<bool> RenameTriggerIfExistsAsync(
        IDbConnection db,
        string? schemaName,
        string tableName,
        string triggerName,
        string newTriggerName,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    );

    /// <summary>
    /// Drops a trigger if it exists.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="schemaName">The schema of the table.</param>
    /// <param name="tableName">The name of the table.</param>
    /// <param name="triggerName">The name of the trigger.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns><c>true</c> if the trigger was dropped; otherwise, <c>false</c>.</returns>
    Task<bool> DropTriggerIfExistsAsync(
        IDbConnection db,
        string? schemaName,
        string tableName,
        string triggerName,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    );
}

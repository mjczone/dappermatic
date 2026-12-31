using System.Data;
using MJCZone.DapperMatic.Models;
using MJCZone.DapperMatic.Providers.Base;

namespace MJCZone.DapperMatic.Providers.Sqlite;

/// <summary>
/// What only SQLite can do, for one connection. Get it with <c>db.Sqlite()</c>.
/// </summary>
public sealed class SqliteConnectionMethods : DatabaseConnectionMethods<DmSqliteTrigger>
{
    /// <summary>
    /// Initializes a new instance of the <see cref="SqliteConnectionMethods"/> class.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="methods">The SQLite methods.</param>
    internal SqliteConnectionMethods(IDbConnection db, ISqliteMethods methods)
        : base(db, methods) { }

    /// <summary>
    /// Creates a trigger if it does not exist.
    /// </summary>
    /// <typeparam name="T">The type representing the table.</typeparam>
    /// <param name="triggerName">The name of the trigger.</param>
    /// <param name="timing">When the trigger runs.</param>
    /// <param name="triggerEvent">What the trigger runs for.</param>
    /// <param name="body">The body: one or more <c>INSERT</c>, <c>UPDATE</c>, <c>DELETE</c> or <c>SELECT</c> statements.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns><c>true</c> if the trigger was created; otherwise, <c>false</c>.</returns>
    public Task<bool> CreateTriggerIfNotExistsAsync<T>(
        string triggerName,
        DmSqliteTriggerTiming timing,
        DmSqliteTriggerEvent triggerEvent,
        string body,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    ) => CreateTriggerIfNotExistsAsync(typeof(T), triggerName, timing, triggerEvent, body, tx, cancellationToken);

    /// <summary>
    /// Creates a trigger if it does not exist.
    /// </summary>
    /// <param name="type">The type representing the table.</param>
    /// <param name="triggerName">The name of the trigger.</param>
    /// <param name="timing">When the trigger runs.</param>
    /// <param name="triggerEvent">What the trigger runs for.</param>
    /// <param name="body">The body: one or more <c>INSERT</c>, <c>UPDATE</c>, <c>DELETE</c> or <c>SELECT</c> statements.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns><c>true</c> if the trigger was created; otherwise, <c>false</c>.</returns>
    public Task<bool> CreateTriggerIfNotExistsAsync(
        Type type,
        string triggerName,
        DmSqliteTriggerTiming timing,
        DmSqliteTriggerEvent triggerEvent,
        string body,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        var (schemaName, tableName) = DmTableFactory.GetTableName(type);
        return CreateTriggerIfNotExistsAsync(schemaName, tableName, triggerName, timing, triggerEvent, body, tx, cancellationToken);
    }

    /// <summary>
    /// Creates a trigger if it does not exist.
    /// </summary>
    /// <param name="schemaName">The schema name.</param>
    /// <param name="tableName">The table name.</param>
    /// <param name="triggerName">The name of the trigger.</param>
    /// <param name="timing">When the trigger runs.</param>
    /// <param name="triggerEvent">What the trigger runs for.</param>
    /// <param name="body">The body: one or more <c>INSERT</c>, <c>UPDATE</c>, <c>DELETE</c> or <c>SELECT</c> statements.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns><c>true</c> if the trigger was created; otherwise, <c>false</c>.</returns>
    public Task<bool> CreateTriggerIfNotExistsAsync(
        string? schemaName,
        string tableName,
        string triggerName,
        DmSqliteTriggerTiming timing,
        DmSqliteTriggerEvent triggerEvent,
        string body,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    ) =>
        CreateTriggerIfNotExistsAsync(
            schemaName,
            tableName,
            new DmSqliteTrigger(triggerName, timing, triggerEvent, body),
            tx,
            cancellationToken
        );
}

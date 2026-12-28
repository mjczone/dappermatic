using System.Data;
using System.Globalization;
using Dapper;
using MJCZone.DapperMatic.Providers.Base;

namespace MJCZone.DapperMatic.Providers.Sqlite;

/// <summary>
/// A migration run on SQLite. Its write transaction is itself the lock: only one connection can hold one.
/// </summary>
/// <remarks>
/// SQLite ignores PRAGMA foreign_keys inside a transaction, and with foreign keys on, the table rebuild behind most of its
/// schema changes is refused for a table that others reference. So they go off for the run, before its transaction starts,
/// and the run checks what it changed itself before committing.
/// </remarks>
internal sealed class SqliteMigrationScope(IDbConnection db, Func<string, string> quote) : DatabaseMigrationScope(db)
{
    private long? _foreignKeys;
    private long? _busyTimeout;

    /// <inheritdoc/>
    public override async Task BeginAsync(TimeSpan lockTimeout)
    {
        _foreignKeys = await Connection.ExecuteScalarAsync<long>("PRAGMA foreign_keys").ConfigureAwait(false);
        _busyTimeout = await Connection.ExecuteScalarAsync<long>("PRAGMA busy_timeout").ConfigureAwait(false);
        await Connection.ExecuteAsync("PRAGMA foreign_keys = 0").ConfigureAwait(false);

        // How long BEGIN waits for another connection's write transaction: the lock timeout, on SQLite.
        await SetAsync("busy_timeout", (long)lockTimeout.TotalMilliseconds).ConfigureAwait(false);
        Transaction = Connection.BeginTransaction();
    }

    /// <inheritdoc/>
    public override Task TakeLockAsync(
        string name,
        TimeSpan timeout,
        Action waiting,
        CancellationToken cancellationToken = default
    ) => Task.CompletedTask;

    /// <inheritdoc/>
    /// <remarks>
    /// Foreign keys are off for the run, so nothing checked rows against a foreign key added to a table that already had
    /// rows. SQLite's own check finds them before the transaction commits.
    /// </remarks>
    public override async Task CheckTablesAsync(
        IEnumerable<string> tableNames,
        CancellationToken cancellationToken = default
    )
    {
        if (_foreignKeys != 1)
        {
            return;
        }

        foreach (var tableName in tableNames)
        {
            var violations = await Connection
                .QueryAsync(
                    new CommandDefinition(
                        $"PRAGMA foreign_key_check({quote(tableName)})",
                        transaction: Transaction,
                        cancellationToken: cancellationToken
                    )
                )
                .ConfigureAwait(false);

            if (violations.Any())
            {
                throw new InvalidOperationException(
                    $"Table '{tableName}' has rows that violate its foreign keys, so nothing was changed. "
                        + $"Run PRAGMA foreign_key_check(\"{tableName}\") to find them."
                );
            }
        }
    }

    /// <inheritdoc/>
    protected override async Task RestoreConnectionAsync()
    {
        if (_foreignKeys is { } foreignKeys)
        {
            await SetAsync("foreign_keys", foreignKeys).ConfigureAwait(false);
        }

        if (_busyTimeout is { } busyTimeout)
        {
            await SetAsync("busy_timeout", busyTimeout).ConfigureAwait(false);
        }
    }

    private Task SetAsync(string pragma, long value) =>
        Connection.ExecuteAsync($"PRAGMA {pragma} = {value.ToString(CultureInfo.InvariantCulture)}");
}

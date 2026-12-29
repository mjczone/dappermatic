using System.Data;
using System.Globalization;
using Dapper;
using MJCZone.DapperMatic.Providers.Base;

namespace MJCZone.DapperMatic.Providers.SqlServer;

/// <summary>
/// A migration run on SQL Server. Its lock belongs to the transaction and ends with it.
/// </summary>
/// <remarks>
/// SQL Server reads its catalog under shared locks, and a run holds exclusive locks on the catalog rows its changes wrote
/// until it commits. Runs in different schemas scan each other's rows, so two of them reading after changing deadlock
/// (MigrateSchemasAsync did, on most runs). A run reads only its own schema and a ledger the migration lock guards, so it
/// reads without those locks. SQL Server keeps a transaction's isolation level on the connection after it ends, so the
/// caller's is put back afterwards.
/// </remarks>
internal sealed class SqlServerMigrationScope(IDbConnection db) : DatabaseMigrationScope(db)
{
    private int? _isolationLevel;

    /// <inheritdoc/>
    public override async Task BeginAsync(TimeSpan lockTimeout)
    {
        _isolationLevel = await Connection
            .ExecuteScalarAsync<int>("SELECT transaction_isolation_level FROM sys.dm_exec_sessions WHERE session_id = @@SPID")
            .ConfigureAwait(false);
        Transaction = Connection.BeginTransaction(IsolationLevel.ReadUncommitted);
    }

    /// <inheritdoc/>
    public override async Task TakeLockAsync(
        string name,
        TimeSpan timeout,
        Action waiting,
        CancellationToken cancellationToken = default
    )
    {
        if (!await TryTakeLockAsync(name, TimeSpan.Zero, cancellationToken).ConfigureAwait(false))
        {
            waiting();
            if (!await TryTakeLockAsync(name, timeout, cancellationToken).ConfigureAwait(false))
            {
                throw LockTimedOut(name, timeout);
            }
        }
    }

    /// <inheritdoc/>
    /// <remarks>
    /// Adding or dropping a foreign key locks the referenced table's definition until the run commits. Runs in several
    /// schemas that reference one shared table deadlocked on it every time, retries included.
    /// </remarks>
    public override Task TakeForeignKeyTurnAsync(
        TimeSpan timeout,
        Action waiting,
        CancellationToken cancellationToken = default
    ) => TakeLockAsync("dappermatic foreign keys to other schemas", timeout, waiting, cancellationToken);

    /// <inheritdoc/>
    protected override async Task RestoreConnectionAsync()
    {
        // A severe error closes the connection, and with it the level; an error here would hide that one.
        if (_isolationLevel is not { } isolation || Connection.State != ConnectionState.Open)
        {
            return;
        }

        var level = isolation switch
        {
            1 => "READ UNCOMMITTED",
            3 => "REPEATABLE READ",
            4 => "SERIALIZABLE",
            5 => "SNAPSHOT",
            _ => "READ COMMITTED",
        };
        await Connection.ExecuteAsync($"SET TRANSACTION ISOLATION LEVEL {level}").ConfigureAwait(false);
    }

    private async Task<bool> TryTakeLockAsync(
        string name,
        TimeSpan timeout,
        CancellationToken cancellationToken
    )
    {
        // 0 and 1 mean granted; -1 timed out; -2, -3 and -999 are a cancellation, a deadlock and an error.
        var result = await Connection.ExecuteScalarAsync<int>(
                new CommandDefinition(
                    """
                    DECLARE @result int;
                    EXEC @result = sp_getapplock @Resource = @name, @LockMode = 'Exclusive',
                        @LockOwner = 'Transaction', @LockTimeout = @timeout;
                    SELECT @result;
                    """,
                    new { name, timeout = (int)timeout.TotalMilliseconds },
                    Transaction,
                    commandTimeout: (int)Math.Ceiling(timeout.TotalSeconds) + 30,
                    cancellationToken: cancellationToken
                )
            )
            .ConfigureAwait(false);

        return result switch
        {
            >= 0 => true,
            -1 => false,
            _ => throw new InvalidOperationException(
                $"SQL Server did not grant the migration lock '{name}' (sp_getapplock returned {result.ToString(CultureInfo.InvariantCulture)})."
            ),
        };
    }
}

using System.Data;
using Dapper;
using MJCZone.DapperMatic.Providers.Base;

namespace MJCZone.DapperMatic.Providers.MySql;

/// <summary>
/// A migration run on MySQL or MariaDB. It has no transaction, so its lock belongs to the session and is released
/// explicitly.
/// </summary>
/// <remarks>
/// MySQL commits schema changes implicitly, so a transaction around the run would promise what it cannot keep.
/// </remarks>
internal sealed class MySqlMigrationScope(IDbConnection db) : DatabaseMigrationScope(db)
{
    private string? _lockName;

    /// <inheritdoc/>
    public override Task BeginAsync(TimeSpan lockTimeout) => Task.CompletedTask;

    /// <inheritdoc/>
    public override async Task TakeLockAsync(
        string name,
        TimeSpan timeout,
        Action waiting,
        CancellationToken cancellationToken = default
    )
    {
        if (!await TryTakeLockAsync(name, 0, cancellationToken).ConfigureAwait(false))
        {
            waiting();
            var seconds = (int)Math.Ceiling(timeout.TotalSeconds);
            if (!await TryTakeLockAsync(name, seconds, cancellationToken).ConfigureAwait(false))
            {
                throw LockTimedOut(name, timeout);
            }
        }

        _lockName = name;
    }

    /// <inheritdoc/>
    protected override async Task ReleaseLockAsync()
    {
        if (_lockName is { } name)
        {
            await Connection.ExecuteScalarAsync<long?>("SELECT RELEASE_LOCK(@name)", new { name }).ConfigureAwait(false);
        }
    }

    private async Task<bool> TryTakeLockAsync(
        string name,
        int seconds,
        CancellationToken cancellationToken
    )
    {
        // 1 means granted, 0 timed out, and NULL an error such as the thread being killed.
        var result = await Connection.ExecuteScalarAsync<long?>(
                new CommandDefinition(
                    "SELECT GET_LOCK(@name, @seconds)",
                    new { name, seconds },
                    commandTimeout: seconds + 30,
                    cancellationToken: cancellationToken
                )
            )
            .ConfigureAwait(false);

        return result switch
        {
            1 => true,
            0 => false,
            _ => throw new InvalidOperationException($"MySQL did not grant the migration lock '{name}'."),
        };
    }
}

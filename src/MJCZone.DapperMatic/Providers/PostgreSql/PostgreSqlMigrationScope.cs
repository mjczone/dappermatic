using System.Buffers.Binary;
using System.Data;
using System.Security.Cryptography;
using System.Text;
using Dapper;
using MJCZone.DapperMatic.Providers.Base;

namespace MJCZone.DapperMatic.Providers.PostgreSql;

/// <summary>
/// A migration run on PostgreSQL. Its lock belongs to the transaction and ends with it.
/// </summary>
/// <remarks>
/// That also keeps the lock correct under Npgsql multiplexing, where a session-level advisory lock could be taken on one
/// physical connection and released on another.
/// </remarks>
internal sealed class PostgreSqlMigrationScope(IDbConnection db) : DatabaseMigrationScope(db)
{
    private static readonly TimeSpan PollInterval = TimeSpan.FromMilliseconds(250);

    /// <inheritdoc/>
    public override async Task TakeLockAsync(
        string name,
        TimeSpan timeout,
        Action waiting,
        CancellationToken cancellationToken = default
    )
    {
        var key = BinaryPrimitives.ReadInt64BigEndian(SHA256.HashData(Encoding.UTF8.GetBytes(name)));
        var deadline = DateTime.UtcNow + timeout;
        var first = true;
        while (
            !await Connection
                .ExecuteScalarAsync<bool>(
                    new CommandDefinition(
                        "SELECT pg_try_advisory_xact_lock(@key)",
                        new { key },
                        Transaction,
                        cancellationToken: cancellationToken
                    )
                )
                .ConfigureAwait(false)
        )
        {
            if (first)
            {
                waiting();
                first = false;
            }

            if (DateTime.UtcNow >= deadline)
            {
                throw LockTimedOut(name, timeout);
            }

            await Task.Delay(PollInterval, cancellationToken).ConfigureAwait(false);
        }
    }
}

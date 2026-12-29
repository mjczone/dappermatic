using System.Data;

namespace MJCZone.DapperMatic.Providers.Base;

/// <summary>
/// The scope of one migration run: its transaction, the lock that makes instances take turns, and the connection
/// settings it changes and puts back. A provider derives from it.
/// </summary>
/// <remarks>
/// The database must release the lock when the connection goes away, so that an instance that dies mid-run cannot hold it
/// forever. A lock row in a table would need a lease, a heartbeat and an expiry instead, and a wrong expiry either stalls
/// the deploy or lets two migrators run at once.
/// </remarks>
public class DatabaseMigrationScope : IAsyncDisposable
{
    /// <summary>
    /// Initializes a new instance of the <see cref="DatabaseMigrationScope"/> class.
    /// </summary>
    /// <param name="db">The database connection.</param>
    public DatabaseMigrationScope(IDbConnection db)
    {
        Connection = db;
    }

    /// <summary>
    /// Gets or sets the run's transaction, or null before it begins and for a provider whose schema changes have none.
    /// </summary>
    public IDbTransaction? Transaction { get; protected set; }

    /// <summary>
    /// Gets the database connection.
    /// </summary>
    protected IDbConnection Connection { get; }

    /// <summary>
    /// Changes the connection settings the run needs and begins its transaction.
    /// </summary>
    /// <param name="lockTimeout">How long to wait for another instance.</param>
    /// <returns>A task that represents the asynchronous operation.</returns>
    public virtual Task BeginAsync(TimeSpan lockTimeout)
    {
        Transaction = Connection.BeginTransaction();
        return Task.CompletedTask;
    }

    /// <summary>
    /// Takes the migration lock, waiting for another instance to release it.
    /// </summary>
    /// <param name="name">The lock's name, of at most 64 characters.</param>
    /// <param name="timeout">How long to wait.</param>
    /// <param name="waiting">Called once if another instance holds the lock, before waiting for it.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>A task that represents the asynchronous operation.</returns>
    /// <exception cref="TimeoutException">The lock was not released in time.</exception>
    public virtual Task TakeLockAsync(
        string name,
        TimeSpan timeout,
        Action waiting,
        CancellationToken cancellationToken = default
    ) => throw new NotSupportedException($"Migrations do not support {Connection.GetDbProviderType()}.");

    /// <summary>
    /// Makes runs in different schemas take turns when they change foreign keys that reference tables outside their schema,
    /// for a database where they would otherwise deadlock. Called before the first change.
    /// </summary>
    /// <param name="timeout">How long to wait.</param>
    /// <param name="waiting">Called once if another run has its turn, before waiting for it.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>A task that represents the asynchronous operation.</returns>
    /// <exception cref="TimeoutException">The other run did not finish in time.</exception>
    public virtual Task TakeForeignKeyTurnAsync(
        TimeSpan timeout,
        Action waiting,
        CancellationToken cancellationToken = default
    ) => Task.CompletedTask;

    /// <summary>
    /// Checks the changed tables before the run commits, and throws if they cannot stay as they are.
    /// </summary>
    /// <param name="tableNames">The names of the tables the run reconciled.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>A task that represents the asynchronous operation.</returns>
    public virtual Task CheckTablesAsync(IEnumerable<string> tableNames, CancellationToken cancellationToken = default) =>
        Task.CompletedTask;

    /// <summary>
    /// Releases the lock, ends the transaction and restores the connection's settings.
    /// </summary>
    /// <returns>A task that represents the asynchronous operation.</returns>
    public async ValueTask DisposeAsync()
    {
        await ReleaseLockAsync().ConfigureAwait(false);
        Transaction?.Dispose();
        await RestoreConnectionAsync().ConfigureAwait(false);
        GC.SuppressFinalize(this);
    }

    /// <summary>
    /// Creates the error for a lock that another instance held for too long.
    /// </summary>
    /// <param name="name">The lock's name.</param>
    /// <param name="timeout">How long the run waited.</param>
    /// <returns>The error.</returns>
    protected static TimeoutException LockTimedOut(string name, TimeSpan timeout) =>
        new(
            $"Another instance held the migration lock '{name}' for longer than {timeout}. It is still migrating, or "
                + "is stuck; the lock is released when its connection closes."
        );

    /// <summary>
    /// Releases a lock that does not end with the transaction.
    /// </summary>
    /// <returns>A task that represents the asynchronous operation.</returns>
    protected virtual Task ReleaseLockAsync() => Task.CompletedTask;

    /// <summary>
    /// Puts back the connection settings that <see cref="BeginAsync"/> changed.
    /// </summary>
    /// <returns>A task that represents the asynchronous operation.</returns>
    protected virtual Task RestoreConnectionAsync() => Task.CompletedTask;
}

using System.Data;

namespace MJCZone.DapperMatic.Interfaces;

/// <summary>
/// Defines methods for values that a database keeps for a connection's session.
/// </summary>
public interface IDatabaseSessionMethods
{
    /// <summary>
    /// Sets values on the connection's session.
    /// </summary>
    /// <param name="db">The database connection, which must be open.</param>
    /// <param name="values">The values, by name.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>A task that represents the asynchronous operation.</returns>
    /// <exception cref="ArgumentException">A name is not one the database accepts.</exception>
    /// <exception cref="InvalidOperationException">The connection string does not allow session values.</exception>
    /// <exception cref="NotSupportedException">The database has no session values.</exception>
    Task SetSessionValuesAsync(
        IDbConnection db,
        IReadOnlyList<KeyValuePair<string, string?>> values,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    );
}

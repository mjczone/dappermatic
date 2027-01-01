using System.Data;
using Dapper;

namespace MJCZone.DapperMatic.Providers.Base;

public abstract partial class DatabaseMethodsBase
{
    /// <inheritdoc/>
    public virtual bool SupportsSessionValues => false;

    /// <summary>
    /// Sets values on the connection's session.
    /// </summary>
    /// <param name="db">The database connection, which must be open.</param>
    /// <param name="values">The values, by name.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>A task that represents the asynchronous operation.</returns>
    public virtual async Task SetSessionValuesAsync(
        IDbConnection db,
        IReadOnlyList<KeyValuePair<string, string?>> values,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        foreach (var (name, value) in values)
        {
            await db.ExecuteAsync(
                    new CommandDefinition(SqlSetSessionValue(name), new { name, value }, tx, cancellationToken: cancellationToken)
                )
                .ConfigureAwait(false);
        }
    }

    /// <summary>
    /// Gets the SQL that sets one session value, from the parameters <c>@name</c> and <c>@value</c>.
    /// </summary>
    /// <param name="name">The value's name, which the provider checks.</param>
    /// <returns>The SQL.</returns>
    protected virtual string SqlSetSessionValue(string name) =>
        throw new NotSupportedException($"{ProviderType} has no session values.");
}

using System.Collections;
using System.Data;
using System.Globalization;
using MJCZone.DapperMatic.Providers;

namespace MJCZone.DapperMatic.Security;

/// <summary>
/// Sets values on a connection's session, for the database's own row-level security to read:
/// on PostgreSQL with <c>set_config</c>, read by policies as
/// <c>NULLIF(current_setting('app.tenant_id', true), '')</c> (a reset connection has an empty string, not null);
/// on SQL Server with <c>sp_set_session_context</c>, read-only, read as <c>SESSION_CONTEXT(N'tenant_id')</c>;
/// on MySQL and MariaDB as user variables, read as <c>@tenant_id</c>, which needs <c>AllowUserVariables=True</c> in the
/// connection string (MySQL views cannot read variables; a function that returns one can).
/// </summary>
/// <remarks>
/// The values live as long as the session: each driver's pool resets them when the connection is returned (Npgsql's
/// DISCARD ALL, SQL Server's sp_reset_connection, MySqlConnector's connection reset), unless that reset is turned off
/// in the connection string. MySql.Data does not reset connections by default, so the next user of a pooled connection
/// would read this one's values: with that driver the connection string must have <c>ConnectionReset=True</c>, or
/// <c>Pooling=False</c>. Do not use this through PgBouncer in transaction or statement mode, which hands the session, and
/// so its values, to other clients. A list is set as its values joined by commas.
/// </remarks>
public static class DmSession
{
    /// <summary>
    /// Sets values on the connection's session, opening it if it is closed.
    /// </summary>
    /// <param name="db">The connection.</param>
    /// <param name="values">The values, by name: <c>app.tenant_id</c> on PostgreSQL (a dotted name, as custom settings
    /// require), any name on SQL Server, a variable name on MySQL.</param>
    /// <param name="tx">The transaction to use, or null.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>A task.</returns>
    /// <exception cref="ArgumentException">A name is not one the provider accepts.</exception>
    /// <exception cref="InvalidOperationException">On MySQL, the connection string does not allow user variables, or
    /// MySql.Data would leave the values on the pooled connection for its next user.</exception>
    /// <exception cref="NotSupportedException">The provider has no session values (SQLite).</exception>
    public static async Task SetAsync(
        IDbConnection db,
        IEnumerable<KeyValuePair<string, object?>> values,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        ArgumentNullException.ThrowIfNull(db);
        ArgumentNullException.ThrowIfNull(values);
        var list = values.ToList();
        if (list.Count == 0)
        {
            return;
        }

        if (db.State != ConnectionState.Open)
        {
            db.Open();
        }

        await DatabaseMethodsProvider
            .GetMethods(db)
            .SetSessionValuesAsync(
                db,
                [.. list.Select(v => new KeyValuePair<string, string?>(v.Key, Text(v.Value)))],
                tx,
                cancellationToken
            )
            .ConfigureAwait(false);
    }

    /// <summary>
    /// Writes a value as the session holds it: text, with a list joined by commas; null stays null.
    /// </summary>
    /// <param name="value">The value.</param>
    /// <returns>The text, or null.</returns>
    private static string? Text(object? value) =>
        value switch
        {
            null => null,
            string s => s,
            IEnumerable list => string.Join(',', list.Cast<object?>().Select(Text)),

            // The invariant culture writes 12/28/2026, which MySQL refuses, and PostgreSQL and SQL Server can take for something else
            // It writes no more digits than there are, because the type datetime of SQL Server reads three at most.
            DateTime d => d.ToString("yyyy-MM-ddTHH:mm:ss.FFFFFFFK", CultureInfo.InvariantCulture),
            DateTimeOffset d => d.ToString("yyyy-MM-ddTHH:mm:ss.FFFFFFFzzz", CultureInfo.InvariantCulture),
            DateOnly d => d.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            TimeOnly t => t.ToString("HH:mm:ss.FFFFFFF", CultureInfo.InvariantCulture),
            IFormattable f => f.ToString(null, CultureInfo.InvariantCulture),
            _ => value.ToString(),
        };
}

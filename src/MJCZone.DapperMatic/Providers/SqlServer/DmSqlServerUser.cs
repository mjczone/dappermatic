namespace MJCZone.DapperMatic.Models;

/// <summary>
/// A user of a SQL Server database. It gets the permissions, and a login of the server connects as it.
/// </summary>
public sealed class DmSqlServerUser
{
    /// <summary>
    /// Initializes a new instance of the <see cref="DmSqlServerUser"/> class.
    /// </summary>
    /// <param name="userName">The name.</param>
    /// <param name="loginName">The login that connects as this user, or null when none does.</param>
    /// <param name="defaultSchema">The schema of names that a query does not qualify.</param>
    public DmSqlServerUser(string userName, string? loginName = null, string? defaultSchema = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(userName);
        if (userName.Length > 128)
        {
            throw new ArgumentException($"The user name '{userName}' is longer than 128 characters.", nameof(userName));
        }

        Name = userName;
        LoginName = string.IsNullOrWhiteSpace(loginName) ? null : loginName;
        DefaultSchema = string.IsNullOrWhiteSpace(defaultSchema) ? null : defaultSchema;
    }

    /// <summary>
    /// Gets the name.
    /// </summary>
    public string Name { get; }

    /// <summary>
    /// Gets the login that connects as this user, or null when none does.
    /// </summary>
    public string? LoginName { get; }

    /// <summary>
    /// Gets the schema of names that a query does not qualify.
    /// </summary>
    public string? DefaultSchema { get; }

    /// <inheritdoc/>
    public override string ToString() => $"user '{Name}'";
}

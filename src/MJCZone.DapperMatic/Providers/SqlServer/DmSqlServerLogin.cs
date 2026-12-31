namespace MJCZone.DapperMatic.Models;

/// <summary>
/// An account of a SQL Server that connects with a password. Every database on the server has the same logins.
/// </summary>
public sealed class DmSqlServerLogin
{
    /// <summary>
    /// Initializes a new instance of the <see cref="DmSqlServerLogin"/> class.
    /// </summary>
    /// <param name="loginName">The name.</param>
    /// <param name="password">The password, or null to leave it as it is.</param>
    /// <param name="defaultDatabase">The database that a connection starts in when it does not name one.</param>
    /// <param name="isEnabled">Whether the login can connect.</param>
    /// <param name="checksPasswordPolicy">Whether the password must meet the password policy of the server.</param>
    public DmSqlServerLogin(
        string loginName,
        string? password = null,
        string? defaultDatabase = null,
        bool isEnabled = true,
        bool checksPasswordPolicy = true
    )
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(loginName);
        if (loginName.Length > 128)
        {
            throw new ArgumentException($"The login name '{loginName}' is longer than 128 characters.", nameof(loginName));
        }

        if (password is { Length: 0 })
        {
            throw new ArgumentException("The password is empty.", nameof(password));
        }

        Name = loginName;
        Password = password;
        DefaultDatabase = string.IsNullOrWhiteSpace(defaultDatabase) ? null : defaultDatabase;
        IsEnabled = isEnabled;
        ChecksPasswordPolicy = checksPasswordPolicy;
    }

    /// <summary>
    /// Gets the name.
    /// </summary>
    public string Name { get; }

    /// <summary>
    /// Gets the password to set. It is null for a login that was read from the database.
    /// </summary>
    public string? Password { get; }

    /// <summary>
    /// Gets the database that a connection starts in when it does not name one.
    /// </summary>
    public string? DefaultDatabase { get; }

    /// <summary>
    /// Gets a value indicating whether the login can connect.
    /// </summary>
    public bool IsEnabled { get; }

    /// <summary>
    /// Gets a value indicating whether the password must meet the password policy of the server.
    /// </summary>
    public bool ChecksPasswordPolicy { get; }

    /// <inheritdoc/>
    public override string ToString() => $"login '{Name}'";
}

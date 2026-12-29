namespace MJCZone.DapperMatic.Models;

/// <summary>
/// A role on a PostgreSQL server. Every database on the server has the same roles.
/// </summary>
public sealed class DmPostgreSqlRole
{
    /// <summary>
    /// Initializes a new instance of the <see cref="DmPostgreSqlRole"/> class.
    /// </summary>
    /// <param name="roleName">The name. Uppercase and lowercase letters are different.</param>
    /// <param name="canLogin">Whether the role can connect to the server.</param>
    /// <param name="password">The password, or null to leave it as it is.</param>
    /// <param name="bypassesRowSecurity">Whether no policy applies to the role.</param>
    public DmPostgreSqlRole(string roleName, bool canLogin = false, string? password = null, bool bypassesRowSecurity = false)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(roleName);
        if (roleName.Length > 63 || roleName is "public" or "PUBLIC")
        {
            throw new ArgumentException(
                $"'{roleName}' cannot be the name of a role: it is longer than 63 characters, or it means every role.",
                nameof(roleName)
            );
        }

        if (password is { Length: 0 })
        {
            throw new ArgumentException("The password is empty.", nameof(password));
        }

        Name = roleName;
        CanLogin = canLogin;
        Password = password;
        BypassesRowSecurity = bypassesRowSecurity;
    }

    /// <summary>
    /// Gets the name.
    /// </summary>
    public string Name { get; }

    /// <summary>
    /// Gets a value indicating whether the role can connect to the server.
    /// </summary>
    public bool CanLogin { get; }

    /// <summary>
    /// Gets the password to set. It is null for a role that was read from the database.
    /// </summary>
    public string? Password { get; }

    /// <summary>
    /// Gets a value indicating whether no policy applies to the role.
    /// </summary>
    public bool BypassesRowSecurity { get; }

    /// <summary>
    /// Gets a value indicating whether the role is a superuser, to whom no policy or permission applies. It is only read.
    /// </summary>
    public bool IsSuperuser { get; internal init; }

    /// <inheritdoc/>
    public override string ToString() => $"role '{Name}'";
}

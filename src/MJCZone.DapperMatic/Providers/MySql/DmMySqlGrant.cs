namespace MJCZone.DapperMatic.Models;

/// <summary>
/// Permissions that a role or user has on a MySQL or MariaDB table, or on a view of it.
/// </summary>
public sealed class DmMySqlGrant : DmProviderElement
{
    /// <summary>
    /// Initializes a new instance of the <see cref="DmMySqlGrant"/> class.
    /// </summary>
    /// <param name="role">The role or user. A user can have a host, as <c>app@10.%</c>.</param>
    /// <param name="privileges">The permissions.</param>
    /// <param name="on">The name of a view of the table, or null for the table itself.</param>
    public DmMySqlGrant(string role, DmMySqlTablePrivileges privileges, string? on = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(role);
        if (privileges == DmMySqlTablePrivileges.None)
        {
            throw new ArgumentException($"The grant to '{role}' has no permission.", nameof(privileges));
        }

        Role = role.Trim();
        Privileges = privileges;
        On = string.IsNullOrWhiteSpace(on) ? null : on.Trim();
    }

    /// <inheritdoc/>
    public override DbProviderType ProviderType => DbProviderType.MySql;

    /// <inheritdoc/>
    public override string Kind => "grant";

    /// <inheritdoc/>
    public override string Name => On is null ? Role : $"{Role} on {On}";

    /// <summary>
    /// Gets the role or user.
    /// </summary>
    public string Role { get; }

    /// <summary>
    /// Gets the permissions.
    /// </summary>
    public DmMySqlTablePrivileges Privileges { get; }

    /// <summary>
    /// Gets the name of a view of the table, or null for the table itself.
    /// </summary>
    public string? On { get; }

    /// <inheritdoc/>
    public override IEnumerable<KeyValuePair<string, string?>> GetFacets() => [new("privileges", Privileges.ToString())];
}

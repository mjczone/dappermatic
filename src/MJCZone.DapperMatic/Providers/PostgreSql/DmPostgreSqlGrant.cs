namespace MJCZone.DapperMatic.Models;

/// <summary>
/// Permissions that a role has on a PostgreSQL table.
/// </summary>
public sealed class DmPostgreSqlGrant : DmProviderElement
{
    /// <summary>
    /// Initializes a new instance of the <see cref="DmPostgreSqlGrant"/> class.
    /// </summary>
    /// <param name="role">The role, or <c>PUBLIC</c> for every role.</param>
    /// <param name="privileges">The permissions.</param>
    public DmPostgreSqlGrant(string role, DmPostgreSqlTablePrivileges privileges)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(role);
        if (privileges == DmPostgreSqlTablePrivileges.None)
        {
            throw new ArgumentException($"The grant to '{role}' has no permission.", nameof(privileges));
        }

        Role = role.Trim();
        Privileges = privileges;
    }

    /// <inheritdoc/>
    public override DbProviderType ProviderType => DbProviderType.PostgreSql;

    /// <inheritdoc/>
    public override string Kind => "grant";

    /// <inheritdoc/>
    public override string Name => Role;

    /// <summary>
    /// Gets the role, or <c>PUBLIC</c> for every role.
    /// </summary>
    public string Role { get; }

    /// <summary>
    /// Gets the permissions.
    /// </summary>
    public DmPostgreSqlTablePrivileges Privileges { get; }

    /// <inheritdoc/>
    public override IEnumerable<KeyValuePair<string, string?>> GetFacets() => [new("privileges", Privileges.ToString())];
}

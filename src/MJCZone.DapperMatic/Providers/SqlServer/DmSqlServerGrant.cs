namespace MJCZone.DapperMatic.Models;

/// <summary>
/// Permissions that a role or user has on a SQL Server table.
/// </summary>
public sealed class DmSqlServerGrant : DmProviderElement
{
    /// <summary>
    /// Initializes a new instance of the <see cref="DmSqlServerGrant"/> class.
    /// </summary>
    /// <param name="role">The role or user, or <c>public</c> for everyone.</param>
    /// <param name="privileges">The permissions.</param>
    public DmSqlServerGrant(string role, DmSqlServerTablePrivileges privileges)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(role);
        if (privileges == DmSqlServerTablePrivileges.None)
        {
            throw new ArgumentException($"The grant to '{role}' has no permission.", nameof(privileges));
        }

        Role = role.Trim();
        Privileges = privileges;
    }

    /// <inheritdoc/>
    public override DbProviderType ProviderType => DbProviderType.SqlServer;

    /// <inheritdoc/>
    public override string Kind => "grant";

    /// <inheritdoc/>
    public override string Name => Role;

    /// <summary>
    /// Gets the role or user, or <c>public</c> for everyone.
    /// </summary>
    public string Role { get; }

    /// <summary>
    /// Gets the permissions.
    /// </summary>
    public DmSqlServerTablePrivileges Privileges { get; }

    /// <inheritdoc/>
    public override IEnumerable<KeyValuePair<string, string?>> GetFacets() => [new("privileges", Privileges.ToString())];
}

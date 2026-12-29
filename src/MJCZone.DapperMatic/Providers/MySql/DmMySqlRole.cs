namespace MJCZone.DapperMatic.Models;

/// <summary>
/// A role on a MySQL or MariaDB server. Every database on the server has the same roles.
/// </summary>
public sealed class DmMySqlRole
{
    /// <summary>
    /// Initializes a new instance of the <see cref="DmMySqlRole"/> class.
    /// </summary>
    /// <param name="roleName">The name.</param>
    public DmMySqlRole(string roleName)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(roleName);
        Name = roleName;
    }

    /// <summary>
    /// Gets the name.
    /// </summary>
    public string Name { get; }

    /// <inheritdoc/>
    public override string ToString() => $"role '{Name}'";
}

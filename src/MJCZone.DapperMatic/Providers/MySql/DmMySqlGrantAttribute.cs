using MJCZone.DapperMatic.Models;

namespace MJCZone.DapperMatic.DataAnnotations;

/// <summary>
/// Gives a role or user permissions on a MySQL or MariaDB table, or on a view of it. The other databases ignore it.
/// </summary>
/// <remarks>
/// Removing the attribute does not take a permission away.
/// </remarks>
[AttributeUsage(AttributeTargets.Class, AllowMultiple = true, Inherited = false)]
public sealed class DmMySqlGrantAttribute : DmProviderElementAttribute
{
    /// <summary>
    /// Initializes a new instance of the <see cref="DmMySqlGrantAttribute"/> class.
    /// </summary>
    /// <param name="role">The role or user. A user can have a host, as <c>app@10.%</c>.</param>
    /// <param name="privileges">The permissions.</param>
    public DmMySqlGrantAttribute(string role, DmMySqlTablePrivileges privileges)
    {
        Role = role;
        Privileges = privileges;
    }

    /// <summary>
    /// Gets the role or user.
    /// </summary>
    public string Role { get; }

    /// <summary>
    /// Gets the permissions.
    /// </summary>
    public DmMySqlTablePrivileges Privileges { get; }

    /// <summary>
    /// Gets or sets the name of a view of the table. When it is not set, the permissions are on the table itself.
    /// </summary>
    public string? On { get; set; }

    /// <inheritdoc/>
    public override IEnumerable<DmProviderElement> CreateElements(string tableName) => [new DmMySqlGrant(Role, Privileges, On)];
}

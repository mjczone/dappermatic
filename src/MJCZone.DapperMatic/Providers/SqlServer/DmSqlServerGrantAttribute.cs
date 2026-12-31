using MJCZone.DapperMatic.Models;

namespace MJCZone.DapperMatic.DataAnnotations;

/// <summary>
/// Gives a role or user permissions on a SQL Server table. The other databases ignore it.
/// </summary>
/// <remarks>
/// Removing the attribute does not take a permission away.
/// </remarks>
[AttributeUsage(AttributeTargets.Class, AllowMultiple = true, Inherited = false)]
public sealed class DmSqlServerGrantAttribute : DmProviderElementAttribute
{
    /// <summary>
    /// Initializes a new instance of the <see cref="DmSqlServerGrantAttribute"/> class.
    /// </summary>
    /// <param name="role">The role or user, or <c>public</c> for everyone.</param>
    /// <param name="privileges">The permissions.</param>
    public DmSqlServerGrantAttribute(string role, DmSqlServerTablePrivileges privileges)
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
    public DmSqlServerTablePrivileges Privileges { get; }

    /// <inheritdoc/>
    public override IEnumerable<DmProviderElement> CreateElements(string tableName) => [new DmSqlServerGrant(Role, Privileges)];
}

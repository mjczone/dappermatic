using MJCZone.DapperMatic.Models;

namespace MJCZone.DapperMatic.DataAnnotations;

/// <summary>
/// Gives a role permissions on a PostgreSQL table. The other databases ignore it.
/// </summary>
/// <remarks>
/// The role can also use the schema of the table, and the sequences of its columns when it can add rows. Removing the
/// attribute does not take a permission away.
/// </remarks>
[AttributeUsage(AttributeTargets.Class, AllowMultiple = true, Inherited = false)]
public sealed class DmPostgreSqlGrantAttribute : DmProviderElementAttribute
{
    /// <summary>
    /// Initializes a new instance of the <see cref="DmPostgreSqlGrantAttribute"/> class.
    /// </summary>
    /// <param name="role">The role, or <c>PUBLIC</c> for every role.</param>
    /// <param name="privileges">The permissions.</param>
    public DmPostgreSqlGrantAttribute(string role, DmPostgreSqlTablePrivileges privileges)
    {
        Role = role;
        Privileges = privileges;
    }

    /// <summary>
    /// Gets the role.
    /// </summary>
    public string Role { get; }

    /// <summary>
    /// Gets the permissions.
    /// </summary>
    public DmPostgreSqlTablePrivileges Privileges { get; }

    /// <inheritdoc/>
    public override IEnumerable<DmProviderElement> CreateElements(string tableName) => [new DmPostgreSqlGrant(Role, Privileges)];
}

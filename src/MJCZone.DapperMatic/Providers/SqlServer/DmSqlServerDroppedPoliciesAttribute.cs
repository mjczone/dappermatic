using MJCZone.DapperMatic.Models;

namespace MJCZone.DapperMatic.DataAnnotations;

/// <summary>
/// Declares policies that a SQL Server table no longer has. The migrator drops them from a table that still has them. The
/// other databases ignore it.
/// </summary>
[AttributeUsage(AttributeTargets.Class, AllowMultiple = true, Inherited = false)]
public sealed class DmSqlServerDroppedPoliciesAttribute : DmProviderElementAttribute
{
    /// <summary>
    /// Initializes a new instance of the <see cref="DmSqlServerDroppedPoliciesAttribute"/> class.
    /// </summary>
    /// <param name="policyNames">The names in the database.</param>
    public DmSqlServerDroppedPoliciesAttribute(params string[] policyNames)
    {
        PolicyNames = policyNames;
    }

    /// <summary>
    /// Gets the names in the database.
    /// </summary>
    public string[] PolicyNames { get; }

    /// <inheritdoc/>
    public override IEnumerable<DmProviderElement> CreateElements(string tableName) => PolicyNames.Select(n => new DmSqlServerDroppedPolicy(n));
}

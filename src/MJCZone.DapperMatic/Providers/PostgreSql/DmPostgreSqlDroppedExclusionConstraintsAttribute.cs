using MJCZone.DapperMatic.Models;

namespace MJCZone.DapperMatic.DataAnnotations;

/// <summary>
/// Declares exclusion constraints that a PostgreSQL table no longer has. The migrator drops them from a table that still has them. The
/// other databases ignore it.
/// </summary>
[AttributeUsage(AttributeTargets.Class, AllowMultiple = true, Inherited = false)]
public sealed class DmPostgreSqlDroppedExclusionConstraintsAttribute : DmProviderElementAttribute
{
    /// <summary>
    /// Initializes a new instance of the <see cref="DmPostgreSqlDroppedExclusionConstraintsAttribute"/> class.
    /// </summary>
    /// <param name="constraintNames">The names in the database.</param>
    public DmPostgreSqlDroppedExclusionConstraintsAttribute(params string[] constraintNames)
    {
        ConstraintNames = constraintNames;
    }

    /// <summary>
    /// Gets the names in the database.
    /// </summary>
    public string[] ConstraintNames { get; }

    /// <inheritdoc/>
    public override IEnumerable<DmProviderElement> CreateElements(string tableName) => ConstraintNames.Select(n => new DmPostgreSqlDroppedExclusionConstraint(n));
}

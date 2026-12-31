using MJCZone.DapperMatic.Models;

namespace MJCZone.DapperMatic.DataAnnotations;

/// <summary>
/// Declares filtered views that a MySQL or MariaDB table no longer has. The migrator drops those that still exist. The
/// other databases ignore it.
/// </summary>
[AttributeUsage(AttributeTargets.Class, AllowMultiple = true, Inherited = false)]
public sealed class DmMySqlDroppedFilteredViewsAttribute : DmProviderElementAttribute
{
    /// <summary>
    /// Initializes a new instance of the <see cref="DmMySqlDroppedFilteredViewsAttribute"/> class.
    /// </summary>
    /// <param name="viewNames">The names in the database.</param>
    public DmMySqlDroppedFilteredViewsAttribute(params string[] viewNames)
    {
        ViewNames = viewNames;
    }

    /// <summary>
    /// Gets the names in the database.
    /// </summary>
    public string[] ViewNames { get; }

    /// <inheritdoc/>
    public override IEnumerable<DmProviderElement> CreateElements(string tableName) => ViewNames.Select(n => new DmMySqlDroppedFilteredView(n));
}

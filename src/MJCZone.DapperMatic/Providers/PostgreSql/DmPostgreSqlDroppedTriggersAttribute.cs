using MJCZone.DapperMatic.Models;

namespace MJCZone.DapperMatic.DataAnnotations;

/// <summary>
/// Declares triggers that a PostgreSQL table no longer has. The migrator drops them from a table that still has them. The other
/// databases ignore it.
/// </summary>
[AttributeUsage(AttributeTargets.Class, AllowMultiple = true, Inherited = false)]
public sealed class DmPostgreSqlDroppedTriggersAttribute : DmProviderElementAttribute
{
    /// <summary>
    /// Initializes a new instance of the <see cref="DmPostgreSqlDroppedTriggersAttribute"/> class.
    /// </summary>
    /// <param name="triggerNames">The names in the database.</param>
    public DmPostgreSqlDroppedTriggersAttribute(params string[] triggerNames)
    {
        TriggerNames = triggerNames;
    }

    /// <summary>
    /// Gets the names in the database.
    /// </summary>
    public string[] TriggerNames { get; }

    /// <inheritdoc/>
    public override IEnumerable<DmProviderElement> CreateElements(string tableName) =>
        TriggerNames.Select(n => new DmDroppedTrigger(DbProviderType.PostgreSql, n));
}

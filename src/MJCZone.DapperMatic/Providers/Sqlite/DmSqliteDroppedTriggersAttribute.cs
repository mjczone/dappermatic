using MJCZone.DapperMatic.Models;

namespace MJCZone.DapperMatic.DataAnnotations;

/// <summary>
/// Declares triggers that a SQLite table no longer has. The migrator drops them from a table that still has them. The other
/// databases ignore it.
/// </summary>
[AttributeUsage(AttributeTargets.Class, AllowMultiple = true, Inherited = false)]
public sealed class DmSqliteDroppedTriggersAttribute : DmProviderElementAttribute
{
    /// <summary>
    /// Initializes a new instance of the <see cref="DmSqliteDroppedTriggersAttribute"/> class.
    /// </summary>
    /// <param name="triggerNames">The names in the database.</param>
    public DmSqliteDroppedTriggersAttribute(params string[] triggerNames)
    {
        TriggerNames = triggerNames;
    }

    /// <summary>
    /// Gets the names in the database.
    /// </summary>
    public string[] TriggerNames { get; }

    /// <inheritdoc/>
    public override IEnumerable<DmProviderElement> CreateElements(string tableName) =>
        TriggerNames.Select(n => new DmDroppedTrigger(DbProviderType.Sqlite, n));
}

using MJCZone.DapperMatic.Models;

namespace MJCZone.DapperMatic.DataAnnotations;

/// <summary>
/// Makes the primary key of a SQL Server table nonclustered, so that the table is not stored in the order of the key. The other
/// databases ignore it.
/// </summary>
/// <remarks>
/// DapperMatic applies this when it creates the table, and does not change an existing key. A model with a clustered index does not
/// need it.
/// </remarks>
[AttributeUsage(AttributeTargets.Class, AllowMultiple = false, Inherited = false)]
public sealed class DmSqlServerNonclusteredPrimaryKeyAttribute : DmProviderElementAttribute
{
    /// <inheritdoc/>
    public override IEnumerable<DmProviderElement> CreateElements(string tableName) =>
        [new DmSqlServerNonclusteredPrimaryKey()];
}

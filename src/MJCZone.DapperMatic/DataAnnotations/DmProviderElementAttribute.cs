using MJCZone.DapperMatic.Models;

namespace MJCZone.DapperMatic.DataAnnotations;

/// <summary>
/// The base of the attributes that are for one database only, such as <c>[DmPostgreSqlPolicy]</c>. The other databases
/// ignore them.
/// </summary>
[AttributeUsage(AttributeTargets.Class, AllowMultiple = true, Inherited = false)]
public abstract class DmProviderElementAttribute : Attribute
{
    /// <summary>
    /// Creates the elements this attribute adds to the table's model.
    /// </summary>
    /// <param name="tableName">The name of the table, for elements that are named after it.</param>
    /// <returns>The elements.</returns>
    public abstract IEnumerable<DmProviderElement> CreateElements(string tableName);
}

using MJCZone.DapperMatic.Models;

namespace MJCZone.DapperMatic.DataAnnotations;

/// <summary>
/// The base of the attributes that give the columns of a .NET enum a type of their own on one database, such as
/// <c>[DmPostgreSqlEnum]</c>. The other databases store the enum as a number.
/// </summary>
[AttributeUsage(AttributeTargets.Enum, Inherited = false)]
public abstract class DmProviderTypeAttribute : Attribute
{
    /// <summary>
    /// Gets the database that has the type.
    /// </summary>
    public abstract DbProviderType ProviderType { get; }

    /// <summary>
    /// Gets the type of the columns, as it is written in SQL.
    /// </summary>
    public abstract string ColumnType { get; }

    /// <summary>
    /// Creates the element that a table with such a column needs.
    /// </summary>
    /// <param name="type">The .NET enum.</param>
    /// <returns>The element.</returns>
    public abstract DmProviderElement CreateElement(Type type);
}

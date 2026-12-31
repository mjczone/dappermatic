using MJCZone.DapperMatic.Models;

namespace MJCZone.DapperMatic.DataAnnotations;

/// <summary>
/// The base of attributes with which a class describes something that only one database has and that belongs to no table.
/// </summary>
[AttributeUsage(AttributeTargets.Class, AllowMultiple = false, Inherited = false)]
public abstract class DmProviderObjectAttribute : Attribute
{
    /// <summary>
    /// Creates the model of what the attribute describes.
    /// </summary>
    /// <param name="type">The class that has the attribute.</param>
    /// <returns>The model.</returns>
    public abstract DmProviderObject ToObject(Type type);
}

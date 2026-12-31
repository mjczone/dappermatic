using MJCZone.DapperMatic.Models;

namespace MJCZone.DapperMatic.DataAnnotations;

/// <summary>
/// The base of the attributes that describe a function of one database with a class.
/// </summary>
[AttributeUsage(AttributeTargets.Class, AllowMultiple = true, Inherited = false)]
public abstract class DmProviderFunctionAttribute : Attribute
{
    /// <summary>
    /// Creates the function that the attribute describes.
    /// </summary>
    /// <returns>The function.</returns>
    public abstract DmProviderFunction ToFunction();
}

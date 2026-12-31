using MJCZone.DapperMatic.Models;

namespace MJCZone.DapperMatic.DataAnnotations;

/// <summary>
/// Declares a PostgreSQL extension that a table needs, such as <c>citext</c>. The other databases ignore it.
/// </summary>
/// <example>
/// [DmPostgreSqlExtension("citext")]
/// public class Customer { }
/// </example>
[AttributeUsage(AttributeTargets.Class, AllowMultiple = true, Inherited = false)]
public sealed class DmPostgreSqlExtensionAttribute : DmProviderElementAttribute
{
    /// <summary>
    /// Initializes a new instance of the <see cref="DmPostgreSqlExtensionAttribute"/> class.
    /// </summary>
    /// <param name="extensionName">The name of the extension.</param>
    public DmPostgreSqlExtensionAttribute(string extensionName)
    {
        ExtensionName = extensionName;
    }

    /// <summary>
    /// Gets the name of the extension.
    /// </summary>
    public string ExtensionName { get; }

    /// <summary>
    /// Gets or sets the schema for the types and functions of the extension. By default, it is the default schema.
    /// </summary>
    public string? SchemaName { get; set; }

    /// <summary>
    /// Gets or sets the version. By default, PostgreSQL chooses it, and DapperMatic does not compare it.
    /// </summary>
    public string? Version { get; set; }

    /// <inheritdoc/>
    public override IEnumerable<DmProviderElement> CreateElements(string tableName) =>
        [new DmPostgreSqlExtension(ExtensionName, SchemaName, Version)];
}

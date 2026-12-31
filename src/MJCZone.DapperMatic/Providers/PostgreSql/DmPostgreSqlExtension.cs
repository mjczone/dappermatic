namespace MJCZone.DapperMatic.Models;

/// <summary>
/// An extension of PostgreSQL, such as <c>citext</c>. A database has it once, for all its schemas.
/// </summary>
public sealed class DmPostgreSqlExtension : DmProviderElement
{
    /// <summary>
    /// Initializes a new instance of the <see cref="DmPostgreSqlExtension"/> class.
    /// </summary>
    /// <param name="extensionName">The name of the extension.</param>
    /// <param name="schemaName">The schema for its types and functions. Null is the default schema.</param>
    /// <param name="version">The version. Null is the one that PostgreSQL chooses.</param>
    public DmPostgreSqlExtension(string extensionName, string? schemaName = null, string? version = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(extensionName);
        Name = extensionName.Trim();
        SchemaName = string.IsNullOrWhiteSpace(schemaName) ? null : schemaName.Trim();
        Version = string.IsNullOrWhiteSpace(version) ? null : version.Trim();
    }

    /// <inheritdoc/>
    public override DbProviderType ProviderType => DbProviderType.PostgreSql;

    /// <inheritdoc/>
    public override string Kind => "extension";

    /// <inheritdoc/>
    public override string Name { get; }

    /// <summary>
    /// Gets the schema for the types and functions of the extension. Null is the default schema.
    /// </summary>
    public string? SchemaName { get; }

    /// <summary>
    /// Gets the version. Null is the one that PostgreSQL chooses.
    /// </summary>
    public string? Version { get; }

    /// <inheritdoc/>
    public override IEnumerable<KeyValuePair<string, string?>> GetFacets() =>
        [new("schema", SchemaName), new("version", Version)];
}

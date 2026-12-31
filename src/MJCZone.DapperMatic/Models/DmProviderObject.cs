namespace MJCZone.DapperMatic.Models;

/// <summary>
/// Something that only one database has and that belongs to no table, such as a materialized view of PostgreSQL. A migrator can
/// create and change it.
/// </summary>
public abstract class DmProviderObject
{
    /// <summary>
    /// Gets the database that has such objects. The others ignore it.
    /// </summary>
    public abstract DbProviderType ProviderType { get; }

    /// <summary>
    /// Gets what it is, in lowercase, such as <c>materialized view</c>.
    /// </summary>
    public abstract string Kind { get; }

    /// <summary>
    /// Gets its name.
    /// </summary>
    public abstract string Name { get; }

    /// <summary>
    /// Gets or sets its schema. Null is the default schema.
    /// </summary>
    public string? SchemaName { get; set; }

    /// <summary>
    /// Gets everything that describes it, except its name. A migrator applies it again when one of these changes.
    /// </summary>
    /// <returns>The names and values.</returns>
    public abstract IEnumerable<KeyValuePair<string, string?>> GetFacets();

    /// <summary>
    /// Copies it into a schema.
    /// </summary>
    /// <param name="schemaName">The schema.</param>
    /// <returns>The copy.</returns>
    internal DmProviderObject InSchema(string? schemaName)
    {
        var copy = (DmProviderObject)MemberwiseClone();
        copy.SchemaName = schemaName;
        return copy;
    }
}

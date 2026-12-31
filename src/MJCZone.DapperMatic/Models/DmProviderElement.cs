namespace MJCZone.DapperMatic.Models;

/// <summary>
/// Something a table has on one database only, such as a PostgreSQL policy. The other databases ignore it.
/// </summary>
/// <remarks>Elements are part of cached, shared models, so they do not change once created.</remarks>
public abstract class DmProviderElement
{
    /// <summary>
    /// Gets the database that has this kind of element.
    /// </summary>
    public abstract DbProviderType ProviderType { get; }

    /// <summary>
    /// Gets the kind of element, in words, such as <c>policy</c>.
    /// </summary>
    public abstract string Kind { get; }

    /// <summary>
    /// Gets the name of the element.
    /// </summary>
    public abstract string Name { get; }

    /// <summary>
    /// Gets a value indicating whether this declares that the table no longer has the element.
    /// </summary>
    public virtual bool IsDrop => false;

    /// <summary>
    /// Gets a value indicating whether the element is written in <c>CREATE TABLE</c>, so that it cannot be added afterwards.
    /// </summary>
    internal virtual bool IsPartOfTable => false;

    /// <summary>
    /// Gets everything about the element that the database should match. The fingerprint of the model covers these values,
    /// so a value that is missing here can change without the migrator noticing.
    /// </summary>
    /// <returns>The values, each with the name of what it is.</returns>
    public abstract IEnumerable<KeyValuePair<string, string?>> GetFacets();

    /// <inheritdoc/>
    public override string ToString() => $"{Kind} '{Name}'";

    /// <summary>
    /// Gets the declared renames of what several tables, perhaps in other schemas, can share. The migrator notes them for each
    /// table, because only one run makes them.
    /// </summary>
    /// <returns>The renames, in words.</returns>
    internal virtual IEnumerable<string> GetSharedRenames() => [];
}

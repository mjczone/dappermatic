namespace MJCZone.DapperMatic.Models;

/// <summary>
/// One change to an element that only one database has, such as a PostgreSQL policy.
/// </summary>
public sealed class DmProviderElementChange
{
    /// <summary>
    /// Initializes a new instance of the <see cref="DmProviderElementChange"/> class.
    /// </summary>
    /// <param name="providerType">The database.</param>
    /// <param name="kind">The kind of element, such as <c>policy</c>.</param>
    /// <param name="name">The name of the element.</param>
    /// <param name="changeType">What happens to the element.</param>
    /// <param name="description">Details, such as what differs, or null.</param>
    public DmProviderElementChange(
        DbProviderType providerType,
        string kind,
        string name,
        DmProviderElementChangeType changeType,
        string? description = null
    )
    {
        ProviderType = providerType;
        Kind = kind;
        Name = name;
        ChangeType = changeType;
        Description = description;
    }

    /// <summary>
    /// Gets the database.
    /// </summary>
    public DbProviderType ProviderType { get; }

    /// <summary>
    /// Gets the kind of element, such as <c>policy</c>.
    /// </summary>
    public string Kind { get; }

    /// <summary>
    /// Gets the name of the element.
    /// </summary>
    public string Name { get; }

    /// <summary>
    /// Gets what happens to the element.
    /// </summary>
    public DmProviderElementChangeType ChangeType { get; }

    /// <summary>
    /// Gets details, such as what differs, or null.
    /// </summary>
    public string? Description { get; }

    /// <summary>
    /// Gets the element, when models of several tables can declare the same one. Null for an element of one table.
    /// </summary>
    internal DmProviderElement? SharedElement { get; init; }

    /// <summary>
    /// Gets the SQL statements that give an element that was dropped, and that is created again, what its model does not have.
    /// </summary>
    internal IReadOnlyList<string> RestoreStatements { get; init; } = [];

    /// <inheritdoc/>
    public override string ToString() =>
        $"{ChangeType.ToString().ToLowerInvariant()} {Kind} '{Name}'" + (Description is null ? string.Empty : $" ({Description})");
}

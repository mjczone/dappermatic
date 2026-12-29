namespace MJCZone.DapperMatic.Models;

/// <summary>
/// Declares that a MySQL or MariaDB table no longer has a filtered view.
/// </summary>
public sealed class DmMySqlDroppedFilteredView : DmProviderElement
{
    /// <summary>
    /// Initializes a new instance of the <see cref="DmMySqlDroppedFilteredView"/> class.
    /// </summary>
    /// <param name="viewName">The name of the filtered view.</param>
    public DmMySqlDroppedFilteredView(string viewName)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(viewName);
        Name = viewName.Trim();
    }

    /// <inheritdoc/>
    public override DbProviderType ProviderType => DbProviderType.MySql;

    /// <inheritdoc/>
    public override string Kind => "dropped filtered view";

    /// <inheritdoc/>
    public override string Name { get; }

    /// <inheritdoc/>
    public override bool IsDrop => true;

    /// <inheritdoc/>
    public override IEnumerable<KeyValuePair<string, string?>> GetFacets() => [];
}

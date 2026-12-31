namespace MJCZone.DapperMatic.Models;

/// <summary>
/// Declares that a table no longer has a trigger, on one database.
/// </summary>
public sealed class DmDroppedTrigger : DmProviderElement
{
    /// <summary>
    /// Initializes a new instance of the <see cref="DmDroppedTrigger"/> class.
    /// </summary>
    /// <param name="providerType">The database.</param>
    /// <param name="triggerName">The name of the trigger.</param>
    public DmDroppedTrigger(DbProviderType providerType, string triggerName)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(triggerName);
        ProviderType = providerType;
        Name = triggerName.Trim();
    }

    /// <inheritdoc/>
    public override DbProviderType ProviderType { get; }

    /// <inheritdoc/>
    public override string Kind => "dropped trigger";

    /// <inheritdoc/>
    public override string Name { get; }

    /// <inheritdoc/>
    public override bool IsDrop => true;

    /// <inheritdoc/>
    public override IEnumerable<KeyValuePair<string, string?>> GetFacets() => [];
}

namespace MJCZone.DapperMatic.Models;

/// <summary>
/// Declares that a PostgreSQL table no longer has an exclusion constraint.
/// </summary>
public sealed class DmPostgreSqlDroppedExclusionConstraint : DmProviderElement
{
    /// <summary>
    /// Initializes a new instance of the <see cref="DmPostgreSqlDroppedExclusionConstraint"/> class.
    /// </summary>
    /// <param name="constraintName">The name of the exclusion constraint.</param>
    public DmPostgreSqlDroppedExclusionConstraint(string constraintName)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(constraintName);
        Name = constraintName.Trim();
    }

    /// <inheritdoc/>
    public override DbProviderType ProviderType => DbProviderType.PostgreSql;

    /// <inheritdoc/>
    public override string Kind => "dropped exclusion constraint";

    /// <inheritdoc/>
    public override string Name { get; }

    /// <inheritdoc/>
    public override bool IsDrop => true;

    /// <inheritdoc/>
    public override IEnumerable<KeyValuePair<string, string?>> GetFacets() => [];
}

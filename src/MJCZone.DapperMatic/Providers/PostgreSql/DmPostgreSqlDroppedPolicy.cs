namespace MJCZone.DapperMatic.Models;

/// <summary>
/// Declares that a PostgreSQL table no longer has a policy.
/// </summary>
public sealed class DmPostgreSqlDroppedPolicy : DmProviderElement
{
    /// <summary>
    /// Initializes a new instance of the <see cref="DmPostgreSqlDroppedPolicy"/> class.
    /// </summary>
    /// <param name="policyName">The name of the policy.</param>
    public DmPostgreSqlDroppedPolicy(string policyName)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(policyName);
        Name = policyName.Trim();
    }

    /// <inheritdoc/>
    public override DbProviderType ProviderType => DbProviderType.PostgreSql;

    /// <inheritdoc/>
    public override string Kind => "dropped policy";

    /// <inheritdoc/>
    public override string Name { get; }

    /// <inheritdoc/>
    public override bool IsDrop => true;

    /// <inheritdoc/>
    public override IEnumerable<KeyValuePair<string, string?>> GetFacets() => [];
}

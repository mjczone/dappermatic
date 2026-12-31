namespace MJCZone.DapperMatic.Models;

/// <summary>
/// Declares that a SQL Server table no longer has a policy.
/// </summary>
public sealed class DmSqlServerDroppedPolicy : DmProviderElement
{
    /// <summary>
    /// Initializes a new instance of the <see cref="DmSqlServerDroppedPolicy"/> class.
    /// </summary>
    /// <param name="policyName">The name of the policy.</param>
    public DmSqlServerDroppedPolicy(string policyName)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(policyName);
        Name = policyName.Trim();
    }

    /// <inheritdoc/>
    public override DbProviderType ProviderType => DbProviderType.SqlServer;

    /// <inheritdoc/>
    public override string Kind => "dropped policy";

    /// <inheritdoc/>
    public override string Name { get; }

    /// <inheritdoc/>
    public override bool IsDrop => true;

    /// <inheritdoc/>
    public override IEnumerable<KeyValuePair<string, string?>> GetFacets() => [];
}

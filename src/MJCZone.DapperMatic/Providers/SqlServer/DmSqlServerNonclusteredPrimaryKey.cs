namespace MJCZone.DapperMatic.Models;

/// <summary>
/// Makes the primary key of a SQL Server table nonclustered, so that the table is not stored in the order of the key.
/// </summary>
/// <remarks>
/// SQL Server decides this when it creates the key. DapperMatic does so with the table, and does not change an existing key. A model
/// with a clustered index does not need this: its primary key is always nonclustered.
/// </remarks>
public sealed class DmSqlServerNonclusteredPrimaryKey : DmProviderElement
{
    /// <inheritdoc/>
    public override DbProviderType ProviderType => DbProviderType.SqlServer;

    /// <inheritdoc/>
    public override string Kind => "primary key";

    /// <inheritdoc/>
    public override string Name => "nonclustered";

    /// <inheritdoc/>
    internal override bool IsPartOfTable => true;

    /// <inheritdoc/>
    public override IEnumerable<KeyValuePair<string, string?>> GetFacets() => [];
}

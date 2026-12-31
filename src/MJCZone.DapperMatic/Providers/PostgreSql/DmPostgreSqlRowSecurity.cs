namespace MJCZone.DapperMatic.Models;

/// <summary>
/// Row-level security on a PostgreSQL table. A policy turns it on by itself.
/// </summary>
public sealed class DmPostgreSqlRowSecurity : DmProviderElement
{
    /// <summary>
    /// Initializes a new instance of the <see cref="DmPostgreSqlRowSecurity"/> class.
    /// </summary>
    /// <param name="isForced">Whether the policies also apply to the owner of the table.</param>
    public DmPostgreSqlRowSecurity(bool isForced = false)
    {
        IsForced = isForced;
    }

    /// <inheritdoc/>
    public override DbProviderType ProviderType => DbProviderType.PostgreSql;

    /// <inheritdoc/>
    public override string Kind => "row-level security";

    /// <inheritdoc/>
    public override string Name => IsForced ? "forced" : "enabled";

    /// <summary>
    /// Gets a value indicating whether the policies also apply to the owner of the table.
    /// </summary>
    public bool IsForced { get; }

    /// <inheritdoc/>
    public override IEnumerable<KeyValuePair<string, string?>> GetFacets() => [new("forced", IsForced ? "1" : "0")];
}

namespace MJCZone.DapperMatic.Models;

/// <summary>
/// The models whose provider elements, such as policies, are dropped for a change to a table and created again after it.
/// </summary>
/// <param name="table">The model of the table.</param>
/// <param name="relatedTables">Other models whose elements can use the table.</param>
/// <param name="appliesDrops">Whether the drops the model declares are made.</param>
public sealed class DmChangeRelease(DmTable table, IReadOnlyList<DmTable> relatedTables, bool appliesDrops)
{
    /// <summary>
    /// Gets the model of the table.
    /// </summary>
    public DmTable Table { get; } = table;

    /// <summary>
    /// Gets the other models whose elements can use the table.
    /// </summary>
    public IReadOnlyList<DmTable> RelatedTables { get; } = relatedTables;

    /// <summary>
    /// Gets a value indicating whether the drops the model declares are made.
    /// </summary>
    public bool AppliesDrops { get; } = appliesDrops;
}

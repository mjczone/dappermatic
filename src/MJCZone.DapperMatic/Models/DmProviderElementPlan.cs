namespace MJCZone.DapperMatic.Models;

/// <summary>
/// The changes that bring a table's provider elements, such as PostgreSQL policies, in line with the model.
/// </summary>
public sealed class DmProviderElementPlan
{
    /// <summary>
    /// Gets the changes, in the order they are made.
    /// </summary>
    public IReadOnlyList<DmProviderElementChange> Changes { get; init; } = [];

    /// <summary>
    /// Gets the differences that are reported and not changed.
    /// </summary>
    public IReadOnlyList<DmSchemaDrift> Drift { get; init; } = [];

    /// <summary>
    /// Gets the changes that the database refused, because of the rows for example. They are tried again on the next run.
    /// </summary>
    public IReadOnlyList<DmSchemaAddition> Blocked { get; init; } = [];

    /// <summary>
    /// Gets the elements of the model that are for another database.
    /// </summary>
    public IReadOnlyList<DmProviderElement> Ignored { get; init; } = [];
}

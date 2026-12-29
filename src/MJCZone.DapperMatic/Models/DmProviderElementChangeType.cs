namespace MJCZone.DapperMatic.Models;

/// <summary>
/// What happens to an element that only one database has.
/// </summary>
public enum DmProviderElementChangeType
{
    /// <summary>
    /// The element is missing and is created.
    /// </summary>
    Created,

    /// <summary>
    /// The element differs from the model and is changed or replaced.
    /// </summary>
    Changed,

    /// <summary>
    /// The element exists under an earlier name and is renamed.
    /// </summary>
    Renamed,

    /// <summary>
    /// The element is declared as dropped and is dropped.
    /// </summary>
    Dropped,
}

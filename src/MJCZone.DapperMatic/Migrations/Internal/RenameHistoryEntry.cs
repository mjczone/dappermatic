namespace MJCZone.DapperMatic.Migrations.Internal;

/// <summary>
/// One reconcile that renamed or dropped something: what it renamed or dropped, and the fingerprint of the model it replaced.
/// </summary>
internal sealed class RenameHistoryEntry
{
    /// <summary>
    /// Initializes a new instance of the <see cref="RenameHistoryEntry"/> class.
    /// </summary>
    /// <param name="supersedes">The fingerprint recorded before the renames, or null when none was.</param>
    /// <param name="at">When the renames were made, in UTC.</param>
    /// <param name="renames">The renames, described.</param>
    /// <param name="droppedNames">The names of the dropped elements, when nothing was renamed.</param>
    public RenameHistoryEntry(string? supersedes, DateTime at, IReadOnlyList<string> renames, IReadOnlyList<string>? droppedNames = null)
    {
        Supersedes = supersedes;
        At = at;
        Renames = renames;
        DroppedNames = droppedNames;
    }

    /// <summary>
    /// Gets the fingerprint recorded before the renames, or null when none was. A model with this fingerprint
    /// is superseded.
    /// </summary>
    public string? Supersedes { get; }

    /// <summary>
    /// Gets when the renames were made, in UTC.
    /// </summary>
    public DateTime At { get; }

    /// <summary>
    /// Gets the renames, described.
    /// </summary>
    public IReadOnlyList<string> Renames { get; }

    /// <summary>
    /// Gets the names of the elements that were dropped, or null when something was renamed or the whole table dropped.
    /// With names, only a model that still has one of them is superseded: the declarations of the drops can be deleted
    /// from a model later, which leaves the model it had before them.
    /// </summary>
    public IReadOnlyList<string>? DroppedNames { get; }
}

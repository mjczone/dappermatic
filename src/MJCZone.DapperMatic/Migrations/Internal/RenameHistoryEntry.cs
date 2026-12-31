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
    /// Gets the fingerprint of a model the table has had, or null when this entry is about renames or drops.
    /// </summary>
    public string? Fingerprint { get; private init; }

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

    /// <summary>
    /// Creates an entry that only notes a model the table has had. It replaces nothing itself, but a later rename or drop
    /// supersedes this model too, not only the one just before it.
    /// </summary>
    /// <param name="fingerprint">The model's fingerprint.</param>
    /// <param name="at">When it stopped being the current model, in UTC.</param>
    /// <returns>The entry.</returns>
    public static RenameHistoryEntry ForModel(string fingerprint, DateTime at) => new(null, at, []) { Fingerprint = fingerprint };
}

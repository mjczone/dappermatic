namespace MJCZone.DapperMatic.Migrations;

/// <summary>
/// A registered sequence, function or view, its fingerprint, and how that compares with what the ledger recorded.
/// </summary>
public sealed class DmObjectState
{
    /// <summary>
    /// Gets what it is: <c>sequence</c>, <c>function</c>, <c>view</c>, or a kind that one database has, such as
    /// <c>materialized view</c>.
    /// </summary>
    public required string Kind { get; init; }

    /// <summary>
    /// Gets its key in the ledger: the kind, a colon and the name with its schema, in lowercase, such as <c>view:public.active_users</c>.
    /// </summary>
    public required string ObjectKey { get; init; }

    /// <summary>
    /// Gets the class that describes it, or null when it was registered as a model.
    /// </summary>
    public Type? ModelType { get; init; }

    /// <summary>
    /// Gets the fingerprint of what the application declares.
    /// </summary>
    public required string Fingerprint { get; init; }

    /// <summary>
    /// Gets the fingerprint the ledger recorded, or null when nothing is recorded.
    /// </summary>
    public string? RecordedFingerprint { get; init; }

    /// <summary>
    /// Gets how the declaration compares with what was recorded.
    /// </summary>
    public required DmTableStatus Status { get; init; }

    /// <summary>
    /// Gets what superseded the declaration, when <see cref="Status"/> is <see cref="DmTableStatus.Superseded"/>.
    /// </summary>
    public string? SupersededBy { get; init; }

    /// <summary>
    /// Gets a value indicating whether a run creates or changes it.
    /// </summary>
    public bool NeedsApply => Status is DmTableStatus.NotRecorded or DmTableStatus.ModelChanged or DmTableStatus.Forced;

    /// <summary>
    /// Returns the key and status.
    /// </summary>
    /// <returns>The key and status.</returns>
    public override string ToString() => $"{ObjectKey}: {Status}";
}

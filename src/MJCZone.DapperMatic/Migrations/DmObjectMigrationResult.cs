namespace MJCZone.DapperMatic.Migrations;

/// <summary>
/// What a migration run did with one registered sequence, function or view.
/// </summary>
public sealed class DmObjectMigrationResult
{
    /// <summary>
    /// Gets its state as the run found it.
    /// </summary>
    public required DmObjectState State { get; init; }

    /// <summary>
    /// Gets what the run did with it.
    /// </summary>
    public required DmObjectMigrationOutcome Outcome { get; init; }

    /// <summary>
    /// Gets why the database refused it, or null.
    /// </summary>
    public string? Blocked { get; init; }

    /// <summary>
    /// Returns the key and outcome.
    /// </summary>
    /// <returns>The key and outcome.</returns>
    public override string ToString() => $"{State.ObjectKey}: {Outcome}{(Blocked is null ? string.Empty : $", because {Blocked}")}";
}

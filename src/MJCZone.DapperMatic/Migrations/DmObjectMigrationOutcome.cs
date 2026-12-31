namespace MJCZone.DapperMatic.Migrations;

/// <summary>
/// What a migration run did with a registered sequence, function or view.
/// </summary>
public enum DmObjectMigrationOutcome
{
    /// <summary>
    /// The declaration did not change, so the run did nothing.
    /// </summary>
    Unchanged,

    /// <summary>
    /// A newer declaration replaced this one, so the run did nothing. See <see cref="DmTableStatus.Superseded"/>.
    /// </summary>
    Superseded,

    /// <summary>
    /// It did not exist, and was created.
    /// </summary>
    Created,

    /// <summary>
    /// It existed, and was changed to what the application declares.
    /// </summary>
    Updated,

    /// <summary>
    /// The declaration did not change, but a table that the view uses did, so the view was dropped and created again.
    /// </summary>
    Recreated,

    /// <summary>
    /// The database cannot have it, such as a sequence on MySQL. Later runs do not try again.
    /// </summary>
    NotSupported,

    /// <summary>
    /// The database refused it. The next run tries again.
    /// </summary>
    Pending,
}

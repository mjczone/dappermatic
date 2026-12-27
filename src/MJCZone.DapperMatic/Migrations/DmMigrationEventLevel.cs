namespace MJCZone.DapperMatic.Migrations;

/// <summary>
/// How much a <see cref="DmMigrationEvent"/> matters.
/// </summary>
public enum DmMigrationEventLevel
{
    /// <summary>
    /// Routine detail, such as a table that needed nothing.
    /// </summary>
    Debug,

    /// <summary>
    /// Work that was done.
    /// </summary>
    Information,

    /// <summary>
    /// Something left undone that needs a person to look at it.
    /// </summary>
    Warning,
}

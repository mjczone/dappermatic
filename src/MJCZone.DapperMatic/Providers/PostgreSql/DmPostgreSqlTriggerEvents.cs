namespace MJCZone.DapperMatic.Models;

/// <summary>
/// What a PostgreSQL trigger runs for.
/// </summary>
[Flags]
public enum DmPostgreSqlTriggerEvents
{
    /// <summary>
    /// No event.
    /// </summary>
    None = 0,

    /// <summary>
    /// <c>INSERT</c>.
    /// </summary>
    Insert = 1,

    /// <summary>
    /// <c>UPDATE</c>.
    /// </summary>
    Update = 2,

    /// <summary>
    /// <c>DELETE</c>.
    /// </summary>
    Delete = 4,

    /// <summary>
    /// <c>TRUNCATE</c>, for a trigger that runs once per statement.
    /// </summary>
    Truncate = 8,
}

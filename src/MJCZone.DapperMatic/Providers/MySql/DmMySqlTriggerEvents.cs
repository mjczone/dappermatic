namespace MJCZone.DapperMatic.Models;

/// <summary>
/// What a MySQL or MariaDB trigger runs for. Only MariaDB 12.0 and later accept more than one event in a trigger.
/// </summary>
[Flags]
public enum DmMySqlTriggerEvents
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
}

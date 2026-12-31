namespace MJCZone.DapperMatic.Models;

/// <summary>
/// What a SQLite trigger runs for. A trigger has one event.
/// </summary>
public enum DmSqliteTriggerEvent
{
    /// <summary>
    /// <c>INSERT</c>.
    /// </summary>
    Insert,

    /// <summary>
    /// <c>UPDATE</c>.
    /// </summary>
    Update,

    /// <summary>
    /// <c>DELETE</c>.
    /// </summary>
    Delete,
}

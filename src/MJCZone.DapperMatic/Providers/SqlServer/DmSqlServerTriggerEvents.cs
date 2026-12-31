namespace MJCZone.DapperMatic.Models;

/// <summary>
/// What a SQL Server trigger runs for.
/// </summary>
[Flags]
public enum DmSqlServerTriggerEvents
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

namespace MJCZone.DapperMatic.Models;

/// <summary>
/// When a SQLite trigger runs.
/// </summary>
public enum DmSqliteTriggerTiming
{
    /// <summary>
    /// Before the row is written. The body cannot change the row.
    /// </summary>
    Before,

    /// <summary>
    /// After the row is written.
    /// </summary>
    After,
}

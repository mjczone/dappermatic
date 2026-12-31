namespace MJCZone.DapperMatic.Models;

/// <summary>
/// When a PostgreSQL trigger runs.
/// </summary>
public enum DmPostgreSqlTriggerTiming
{
    /// <summary>
    /// Before the row is written. The body can change <c>NEW</c>.
    /// </summary>
    Before,

    /// <summary>
    /// After the row is written.
    /// </summary>
    After,
}

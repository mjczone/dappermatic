namespace MJCZone.DapperMatic.Models;

/// <summary>
/// When a MySQL or MariaDB trigger runs.
/// </summary>
public enum DmMySqlTriggerTiming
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

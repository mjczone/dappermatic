namespace MJCZone.DapperMatic.Models;

/// <summary>
/// When a SQL Server trigger runs. SQL Server has no trigger that runs before the change.
/// </summary>
public enum DmSqlServerTriggerTiming
{
    /// <summary>
    /// After the statement has changed the table.
    /// </summary>
    After,

    /// <summary>
    /// Instead of the statement, which then changes nothing itself.
    /// </summary>
    InsteadOf,
}

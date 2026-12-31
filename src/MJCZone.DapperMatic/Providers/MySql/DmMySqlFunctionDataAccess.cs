namespace MJCZone.DapperMatic.Models;

/// <summary>
/// What a MySQL or MariaDB function says that it does with data.
/// </summary>
public enum DmMySqlFunctionDataAccess
{
    /// <summary>
    /// The function has SQL that neither reads nor writes data. This is the default.
    /// </summary>
    ContainsSql,

    /// <summary>
    /// The function has no SQL.
    /// </summary>
    NoSql,

    /// <summary>
    /// The function reads data.
    /// </summary>
    ReadsSqlData,

    /// <summary>
    /// The function writes data.
    /// </summary>
    ModifiesSqlData,
}

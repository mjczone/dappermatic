namespace MJCZone.DapperMatic.Models;

/// <summary>
/// Permissions on a MySQL or MariaDB table or view.
/// </summary>
[Flags]
public enum DmMySqlTablePrivileges
{
    /// <summary>
    /// No permission.
    /// </summary>
    None = 0,

    /// <summary>
    /// Read rows.
    /// </summary>
    Select = 1,

    /// <summary>
    /// Add rows.
    /// </summary>
    Insert = 2,

    /// <summary>
    /// Change rows.
    /// </summary>
    Update = 4,

    /// <summary>
    /// Delete rows.
    /// </summary>
    Delete = 8,

    /// <summary>
    /// Read, add, change and delete rows.
    /// </summary>
    ReadWrite = Select | Insert | Update | Delete,
}

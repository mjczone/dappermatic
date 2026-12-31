namespace MJCZone.DapperMatic.Models;

/// <summary>
/// How SQL Server compresses the data of an index.
/// </summary>
public enum DmSqlServerCompression
{
    /// <summary>
    /// What SQL Server does by default: no compression, or the ordinary compression of a columnstore index.
    /// </summary>
    Default,

    /// <summary>
    /// Stores values in as few bytes as they need. Not for a columnstore index.
    /// </summary>
    Row,

    /// <summary>
    /// Also stores values that are repeated in a page only once. Not for a columnstore index.
    /// </summary>
    Page,

    /// <summary>
    /// Compresses a columnstore index further. Reading it takes longer.
    /// </summary>
    ColumnstoreArchive,
}

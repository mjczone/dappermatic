namespace MJCZone.DapperMatic.Models;

/// <summary>
/// The kind of an index on MySQL or MariaDB.
/// </summary>
public enum DmMySqlIndexType
{
    /// <summary>
    /// An ordinary index.
    /// </summary>
    Default,

    /// <summary>
    /// A full-text index, for <c>MATCH ... AGAINST</c>.
    /// </summary>
    FullText,

    /// <summary>
    /// A spatial index. Its column must not accept nulls.
    /// </summary>
    Spatial,

    /// <summary>
    /// A vector index, which only MariaDB 11.7 and later have. Its column must not accept nulls.
    /// </summary>
    Vector,
}

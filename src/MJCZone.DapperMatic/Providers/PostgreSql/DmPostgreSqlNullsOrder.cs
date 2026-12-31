namespace MJCZone.DapperMatic.Models;

/// <summary>
/// Where the nulls of a column are in a PostgreSQL index.
/// </summary>
public enum DmPostgreSqlNullsOrder
{
    /// <summary>
    /// Last in an ascending index, and first in a descending one.
    /// </summary>
    Default,

    /// <summary>
    /// Before the other values.
    /// </summary>
    First,

    /// <summary>
    /// After the other values.
    /// </summary>
    Last,
}

namespace MJCZone.DapperMatic.Models;

/// <summary>
/// The commands a PostgreSQL policy applies to.
/// </summary>
public enum DmPostgreSqlPolicyCommand
{
    /// <summary>
    /// Every command.
    /// </summary>
    All,

    /// <summary>
    /// SELECT.
    /// </summary>
    Select,

    /// <summary>
    /// INSERT.
    /// </summary>
    Insert,

    /// <summary>
    /// UPDATE.
    /// </summary>
    Update,

    /// <summary>
    /// DELETE.
    /// </summary>
    Delete,
}

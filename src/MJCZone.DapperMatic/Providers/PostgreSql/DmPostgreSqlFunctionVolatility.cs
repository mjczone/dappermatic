namespace MJCZone.DapperMatic.Models;

/// <summary>
/// What a PostgreSQL function promises about its result.
/// </summary>
public enum DmPostgreSqlFunctionVolatility
{
    /// <summary>
    /// The result can change at any time, or the function changes data. This is the default.
    /// </summary>
    Volatile,

    /// <summary>
    /// The result stays the same within one statement. The function changes nothing.
    /// </summary>
    Stable,

    /// <summary>
    /// The result is always the same for the same arguments. Only such a function can be in an index.
    /// </summary>
    Immutable,
}

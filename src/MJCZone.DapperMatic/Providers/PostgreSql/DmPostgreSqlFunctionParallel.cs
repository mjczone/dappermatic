namespace MJCZone.DapperMatic.Models;

/// <summary>
/// Whether PostgreSQL can use a function in a parallel query.
/// </summary>
public enum DmPostgreSqlFunctionParallel
{
    /// <summary>
    /// A query with the function never runs in parallel. This is the default.
    /// </summary>
    Unsafe,

    /// <summary>
    /// Only the first process of a parallel query can run the function.
    /// </summary>
    Restricted,

    /// <summary>
    /// Every process of a parallel query can run the function.
    /// </summary>
    Safe,
}

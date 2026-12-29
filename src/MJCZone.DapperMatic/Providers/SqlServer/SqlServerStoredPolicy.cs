using MJCZone.DapperMatic.Models;

namespace MJCZone.DapperMatic.Providers.SqlServer;

/// <summary>
/// A security policy as SQL Server stores it, for one of the tables it covers.
/// </summary>
/// <param name="policy">The policy.</param>
/// <param name="id">The object ID.</param>
/// <param name="schemaName">The schema of the policy, which can differ from that of the table when it was not created here.</param>
/// <param name="coversOtherTables">Whether it also has predicates on other tables.</param>
/// <param name="predicates">The predicates on the table.</param>
/// <param name="ownFunctions">The functions that DapperMatic created for the policy.</param>
internal sealed class SqlServerStoredPolicy(
    DmSqlServerPolicy policy,
    int id,
    string schemaName,
    bool coversOtherTables,
    IReadOnlyList<SqlServerStoredPredicate> predicates,
    IReadOnlyList<(int Id, string SchemaName, string Name)> ownFunctions
)
{
    /// <summary>
    /// Gets the policy.
    /// </summary>
    public DmSqlServerPolicy Policy { get; } = policy;

    /// <summary>
    /// Gets the object ID.
    /// </summary>
    public int Id { get; } = id;

    /// <summary>
    /// Gets the schema of the policy, which can differ from that of the table when it was not created here.
    /// </summary>
    public string SchemaName { get; } = schemaName;

    /// <summary>
    /// Gets a value indicating whether it also has predicates on other tables.
    /// </summary>
    public bool CoversOtherTables { get; } = coversOtherTables;

    /// <summary>
    /// Gets the predicates on the table.
    /// </summary>
    public IReadOnlyList<SqlServerStoredPredicate> Predicates { get; } = predicates;

    /// <summary>
    /// Gets the functions that DapperMatic created for the policy.
    /// </summary>
    public IReadOnlyList<(int Id, string SchemaName, string Name)> OwnFunctions { get; } = ownFunctions;
}

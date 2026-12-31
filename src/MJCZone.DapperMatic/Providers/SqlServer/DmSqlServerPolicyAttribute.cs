using MJCZone.DapperMatic.Models;
using MJCZone.DapperMatic.Providers;

namespace MJCZone.DapperMatic.DataAnnotations;

/// <summary>
/// Declares the security policy of a SQL Server table. The other databases ignore it.
/// </summary>
/// <remarks>
/// The conditions are SQL, so they use the names of columns, not of properties. <c>{schema}</c> stands for the schema of the
/// table. DapperMatic creates the function that SQL Server needs for each condition.
/// </remarks>
/// <example>
/// [DmSqlServerPolicy(Filter = OwnOrganization, Block = OwnOrganization)]
/// public class Project
/// {
///     private const string OwnOrganization = "organization_id = CAST(SESSION_CONTEXT(N'app.organization_id') AS uniqueidentifier)";
/// }
/// </example>
[AttributeUsage(AttributeTargets.Class, AllowMultiple = false, Inherited = false)]
public sealed class DmSqlServerPolicyAttribute : DmProviderElementAttribute
{
    /// <summary>
    /// Initializes a new instance of the <see cref="DmSqlServerPolicyAttribute"/> class.
    /// </summary>
    /// <param name="policyName">The name of the policy. When it is not set, the name is that of the table with <c>_policy</c> after it.</param>
    public DmSqlServerPolicyAttribute(string? policyName = null)
    {
        PolicyName = policyName;
    }

    /// <summary>
    /// Gets the name of the policy.
    /// </summary>
    public string? PolicyName { get; }

    /// <summary>
    /// Gets or sets the condition that decides which rows a command can see. When it is not set, every row is visible.
    /// </summary>
    /// <remarks>
    /// It does not check what is written: with only a filter, a user can add a row that belongs to someone else. Use
    /// <see cref="Block"/> for that.
    /// </remarks>
    public string? Filter { get; set; }

    /// <summary>
    /// Gets or sets the condition that decides which rows any command can write. Use it, or the ones for each command.
    /// </summary>
    public string? Block { get; set; }

    /// <summary>
    /// Gets or sets the condition that a new row must meet.
    /// </summary>
    public string? BlockInsert { get; set; }

    /// <summary>
    /// Gets or sets the condition that a changed row must meet with its new values.
    /// </summary>
    public string? BlockUpdate { get; set; }

    /// <summary>
    /// Gets or sets the condition that a row must meet, with its old values, to be changed.
    /// </summary>
    public string? BlockUpdateBefore { get; set; }

    /// <summary>
    /// Gets or sets the condition that a row must meet to be deleted.
    /// </summary>
    public string? BlockDelete { get; set; }

    /// <summary>
    /// Gets or sets a value indicating whether SQL Server applies the policy.
    /// </summary>
    public bool IsEnabled { get; set; } = true;

    /// <summary>
    /// Gets or sets the names this policy has had before, most recent first. A policy under one of them is renamed.
    /// </summary>
    public string[]? PreviousNames { get; set; }

    /// <inheritdoc/>
    public override IEnumerable<DmProviderElement> CreateElements(string tableName) =>
        [
            new DmSqlServerPolicy(
                string.IsNullOrWhiteSpace(PolicyName) ? DbProviderUtils.GeneratePolicyName(tableName) : PolicyName,
                Filter,
                Block,
                BlockInsert,
                BlockUpdate,
                BlockUpdateBefore,
                BlockDelete,
                IsEnabled,
                PreviousNames
            ),
        ];
}

using MJCZone.DapperMatic.Models;

namespace MJCZone.DapperMatic.DataAnnotations;

/// <summary>
/// Declares a row-level security policy on a PostgreSQL table, and turns row-level security on for it. The other
/// databases ignore it.
/// </summary>
/// <remarks>
/// The conditions are SQL, so they use the names of columns, not of properties. <c>{schema}</c> stands for the schema of the
/// table.
/// </remarks>
/// <example>
/// [DmPostgreSqlPolicy("org_member", Using = "organization_id = app.current_org_id()")]
/// public class Project { }
/// </example>
[AttributeUsage(AttributeTargets.Class, AllowMultiple = true, Inherited = false)]
public sealed class DmPostgreSqlPolicyAttribute : DmProviderElementAttribute
{
    /// <summary>
    /// Initializes a new instance of the <see cref="DmPostgreSqlPolicyAttribute"/> class.
    /// </summary>
    /// <param name="policyName">The name of the policy.</param>
    public DmPostgreSqlPolicyAttribute(string policyName)
    {
        PolicyName = policyName;
    }

    /// <summary>
    /// Gets the name of the policy.
    /// </summary>
    public string PolicyName { get; }

    /// <summary>
    /// Gets or sets the condition that decides which existing rows a command can see.
    /// </summary>
    public string? Using { get; set; }

    /// <summary>
    /// Gets or sets the condition that decides which new or changed rows a command can write. When it is not set,
    /// PostgreSQL uses <see cref="Using"/>.
    /// </summary>
    public string? WithCheck { get; set; }

    /// <summary>
    /// Gets or sets the commands the policy applies to.
    /// </summary>
    public DmPostgreSqlPolicyCommand Command { get; set; }

    /// <summary>
    /// Gets or sets the roles the policy applies to. When it is not set, the policy applies to every role.
    /// </summary>
    public string[]? Roles { get; set; }

    /// <summary>
    /// Gets or sets a value indicating whether the condition always applies. PostgreSQL combines ordinary policies with OR,
    /// and restrictive ones with AND.
    /// </summary>
    public bool IsRestrictive { get; set; }

    /// <summary>
    /// Gets or sets the names this policy has had before, most recent first. A policy under one of them is renamed.
    /// </summary>
    public string[]? PreviousNames { get; set; }

    /// <inheritdoc/>
    public override IEnumerable<DmProviderElement> CreateElements(string tableName) =>
        [new DmPostgreSqlPolicy(PolicyName, Using, WithCheck, Command, Roles, IsRestrictive, PreviousNames)];
}

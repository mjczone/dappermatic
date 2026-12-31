namespace MJCZone.DapperMatic.Models;

/// <summary>
/// A row-level security policy on a PostgreSQL table.
/// </summary>
public sealed class DmPostgreSqlPolicy : DmProviderElement
{
    /// <summary>
    /// Initializes a new instance of the <see cref="DmPostgreSqlPolicy"/> class.
    /// </summary>
    /// <param name="policyName">The name of the policy.</param>
    /// <param name="using">The condition that decides which existing rows a command can see.</param>
    /// <param name="withCheck">The condition that decides which new or changed rows a command can write. When it is null, PostgreSQL uses <paramref name="using"/>.</param>
    /// <param name="command">The commands the policy applies to.</param>
    /// <param name="roles">The roles the policy applies to. None means every role.</param>
    /// <param name="isRestrictive">Whether the condition always applies. Otherwise the policy gives access in addition to the other ones.</param>
    /// <param name="previousNames">The names the policy has had before, most recent first.</param>
    public DmPostgreSqlPolicy(
        string policyName,
        string? @using = null,
        string? withCheck = null,
        DmPostgreSqlPolicyCommand command = DmPostgreSqlPolicyCommand.All,
        IEnumerable<string>? roles = null,
        bool isRestrictive = false,
        IEnumerable<string>? previousNames = null
    )
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(policyName);
        Name = policyName.Trim();
        if (Name.Length > 63)
        {
            // PostgreSQL would cut it off, and the policy would never be found again under its own name
            throw new ArgumentException($"The policy name '{Name}' is longer than 63 characters.", nameof(policyName));
        }
        Using = string.IsNullOrWhiteSpace(@using) ? null : @using;
        WithCheck = string.IsNullOrWhiteSpace(withCheck) ? null : withCheck;
        Command = command;
        Roles = [.. roles ?? []];
        IsRestrictive = isRestrictive;
        PreviousNames = [.. previousNames ?? []];

        if (Using is null && WithCheck is null)
        {
            throw new ArgumentException($"Policy '{Name}' has no condition.", nameof(@using));
        }

        if (command == DmPostgreSqlPolicyCommand.Insert && Using is not null)
        {
            throw new ArgumentException($"Policy '{Name}' is for INSERT, which has no existing rows: use WithCheck instead of Using.", nameof(@using));
        }

        if (command is DmPostgreSqlPolicyCommand.Select or DmPostgreSqlPolicyCommand.Delete && WithCheck is not null)
        {
            throw new ArgumentException($"Policy '{Name}' is for {command.ToString().ToUpperInvariant()}, which writes no rows: use Using instead of WithCheck.", nameof(withCheck));
        }

        if (Roles.Any(string.IsNullOrWhiteSpace))
        {
            throw new ArgumentException($"Policy '{Name}' names an empty role.", nameof(roles));
        }
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="DmPostgreSqlPolicy"/> class with what the database says, unchecked:
    /// PostgreSQL also takes policies without a condition.
    /// </summary>
    private DmPostgreSqlPolicy(
        string storedName,
        string? storedUsing,
        string? storedCheck,
        DmPostgreSqlPolicyCommand command,
        string[] roles,
        bool isRestrictive
    )
    {
        Name = storedName;
        Using = storedUsing;
        WithCheck = storedCheck;
        Command = command;
        Roles = roles;
        IsRestrictive = isRestrictive;
        PreviousNames = [];
    }

    /// <inheritdoc/>
    public override DbProviderType ProviderType => DbProviderType.PostgreSql;

    /// <inheritdoc/>
    public override string Kind => "policy";

    /// <inheritdoc/>
    public override string Name { get; }

    /// <summary>
    /// Gets the condition that decides which existing rows a command can see.
    /// </summary>
    public string? Using { get; }

    /// <summary>
    /// Gets the condition that decides which new or changed rows a command can write.
    /// </summary>
    public string? WithCheck { get; }

    /// <summary>
    /// Gets the commands the policy applies to.
    /// </summary>
    public DmPostgreSqlPolicyCommand Command { get; }

    /// <summary>
    /// Gets the roles the policy applies to. None means every role.
    /// </summary>
    public IReadOnlyList<string> Roles { get; }

    /// <summary>
    /// Gets a value indicating whether the condition always applies. Otherwise the policy gives access in addition to the
    /// other ones.
    /// </summary>
    public bool IsRestrictive { get; }

    /// <summary>
    /// Gets the names the policy has had before, most recent first.
    /// </summary>
    public IReadOnlyList<string> PreviousNames { get; }

    /// <inheritdoc/>
    public override IEnumerable<KeyValuePair<string, string?>> GetFacets() =>
        [
            new("using", Using),
            new("with-check", WithCheck),
            new("command", Command.ToString()),
            new("restrictive", IsRestrictive ? "1" : "0"),
            .. Roles.Order(StringComparer.Ordinal).Select(r => new KeyValuePair<string, string?>("role", r)),
            .. PreviousNames.Select(p => new KeyValuePair<string, string?>("previous", p)),
        ];

    /// <summary>
    /// Creates a policy from what the database stores.
    /// </summary>
    /// <param name="name">The name.</param>
    /// <param name="using">The condition on existing rows.</param>
    /// <param name="withCheck">The condition on written rows.</param>
    /// <param name="command">The commands.</param>
    /// <param name="roles">The roles.</param>
    /// <param name="isRestrictive">Whether the condition always applies.</param>
    /// <returns>The policy.</returns>
    internal static DmPostgreSqlPolicy FromDatabase(
        string name,
        string? @using,
        string? withCheck,
        DmPostgreSqlPolicyCommand command,
        string[] roles,
        bool isRestrictive
    ) => new(name, @using, withCheck, command, roles, isRestrictive);
}

namespace MJCZone.DapperMatic.Models;

/// <summary>
/// The security policy of a SQL Server table.
/// </summary>
/// <remarks>
/// Each condition is SQL about one row of the table. DapperMatic creates the function that SQL Server needs for it.
/// </remarks>
public sealed class DmSqlServerPolicy : DmProviderElement
{
    /// <summary>
    /// Initializes a new instance of the <see cref="DmSqlServerPolicy"/> class.
    /// </summary>
    /// <param name="policyName">The name of the policy.</param>
    /// <param name="filter">The condition that decides which rows a command can see. When it is null, every row is visible.</param>
    /// <param name="block">The condition that decides which rows any command can write. Use it, or the ones for each command.</param>
    /// <param name="blockInsert">The condition that a new row must meet.</param>
    /// <param name="blockUpdate">The condition that a changed row must meet with its new values.</param>
    /// <param name="blockUpdateBefore">The condition that a row must meet, with its old values, to be changed.</param>
    /// <param name="blockDelete">The condition that a row must meet to be deleted.</param>
    /// <param name="isEnabled">Whether SQL Server applies the policy.</param>
    /// <param name="previousNames">The names the policy has had before, most recent first.</param>
    public DmSqlServerPolicy(
        string policyName,
        string? filter = null,
        string? block = null,
        string? blockInsert = null,
        string? blockUpdate = null,
        string? blockUpdateBefore = null,
        string? blockDelete = null,
        bool isEnabled = true,
        IEnumerable<string>? previousNames = null
    )
        : this(
            policyName?.Trim() ?? string.Empty,
            [filter, block, blockInsert, blockUpdate, blockUpdateBefore, blockDelete],
            isEnabled,
            [.. previousNames ?? []]
        )
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(policyName);
        if (Name.Length > 100)
        {
            // The functions are named after the policy, and SQL Server allows 128 characters
            throw new ArgumentException($"The policy name '{Name}' is longer than 100 characters.", nameof(policyName));
        }

        var hasOwnBlock = (BlockInsert ?? BlockUpdate ?? BlockUpdateBefore ?? BlockDelete) is not null;
        if (Filter is null && Block is null && !hasOwnBlock)
        {
            throw new ArgumentException($"Policy '{Name}' has no condition.", nameof(filter));
        }

        if (Block is not null && hasOwnBlock)
        {
            throw new ArgumentException(
                $"Policy '{Name}' has a condition for every write, so SQL Server does not take another one for a single command.",
                nameof(block)
            );
        }
    }

    private DmSqlServerPolicy(string name, string?[] conditions, bool isEnabled, string[] previousNames)
    {
        string? Condition(int index) => string.IsNullOrWhiteSpace(conditions[index]) ? null : conditions[index];

        Name = name;
        Filter = Condition(0);
        Block = Condition(1);
        BlockInsert = Condition(2);
        BlockUpdate = Condition(3);
        BlockUpdateBefore = Condition(4);
        BlockDelete = Condition(5);
        IsEnabled = isEnabled;
        PreviousNames = previousNames;
    }

    /// <inheritdoc/>
    public override DbProviderType ProviderType => DbProviderType.SqlServer;

    /// <inheritdoc/>
    public override string Kind => "policy";

    /// <inheritdoc/>
    public override string Name { get; }

    /// <summary>
    /// Gets the condition that decides which rows a command can see.
    /// </summary>
    public string? Filter { get; }

    /// <summary>
    /// Gets the condition that decides which rows any command can write.
    /// </summary>
    public string? Block { get; }

    /// <summary>
    /// Gets the condition that a new row must meet.
    /// </summary>
    public string? BlockInsert { get; }

    /// <summary>
    /// Gets the condition that a changed row must meet with its new values.
    /// </summary>
    public string? BlockUpdate { get; }

    /// <summary>
    /// Gets the condition that a row must meet, with its old values, to be changed.
    /// </summary>
    public string? BlockUpdateBefore { get; }

    /// <summary>
    /// Gets the condition that a row must meet to be deleted.
    /// </summary>
    public string? BlockDelete { get; }

    /// <summary>
    /// Gets a value indicating whether SQL Server applies the policy.
    /// </summary>
    public bool IsEnabled { get; }

    /// <summary>
    /// Gets the names the policy has had before, most recent first.
    /// </summary>
    public IReadOnlyList<string> PreviousNames { get; }

    /// <inheritdoc/>
    public override IEnumerable<KeyValuePair<string, string?>> GetFacets() =>
        [
            new("filter", Filter),
            new("block", Block),
            new("block-insert", BlockInsert),
            new("block-update", BlockUpdate),
            new("block-update-before", BlockUpdateBefore),
            new("block-delete", BlockDelete),
            new("enabled", IsEnabled ? "1" : "0"),
            .. PreviousNames.Select(p => new KeyValuePair<string, string?>("previous", p)),
        ];

    /// <summary>
    /// Creates a policy from what the database stores, unchecked: SQL Server also takes policies without a condition.
    /// </summary>
    /// <param name="name">The name.</param>
    /// <param name="conditions">The conditions, in the order of the parameters of the public constructor.</param>
    /// <param name="isEnabled">Whether SQL Server applies the policy.</param>
    /// <returns>The policy.</returns>
    internal static DmSqlServerPolicy FromDatabase(string name, string?[] conditions, bool isEnabled) =>
        new(name, conditions, isEnabled, []);

    /// <summary>
    /// Creates the same policy with another name.
    /// </summary>
    /// <param name="name">The name.</param>
    /// <returns>The policy.</returns>
    internal DmSqlServerPolicy WithName(string name) =>
        new(name, Filter, Block, BlockInsert, BlockUpdate, BlockUpdateBefore, BlockDelete, IsEnabled);
}

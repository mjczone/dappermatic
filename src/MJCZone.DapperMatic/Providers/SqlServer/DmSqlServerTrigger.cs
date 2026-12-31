namespace MJCZone.DapperMatic.Models;

/// <summary>
/// A trigger on a SQL Server table.
/// </summary>
/// <remarks>
/// SQL Server runs a trigger once for each statement. The tables <c>inserted</c> and <c>deleted</c> have all changed rows, so the
/// body must work for any number of them, and also for none.
/// </remarks>
public sealed class DmSqlServerTrigger : DmProviderTrigger
{
    /// <summary>
    /// Initializes a new instance of the <see cref="DmSqlServerTrigger"/> class.
    /// </summary>
    /// <param name="triggerName">The name of the trigger.</param>
    /// <param name="timing">When the trigger runs.</param>
    /// <param name="events">What the trigger runs for.</param>
    /// <param name="body">The body, in Transact-SQL.</param>
    /// <param name="executeAs">The user whose permissions the body runs with: <c>OWNER</c> or the name of a user. Without it, those of the current user.</param>
    /// <param name="isNotForReplication">Whether changes by replication do not run the trigger.</param>
    /// <param name="isEnabled">Whether the trigger is on.</param>
    /// <param name="previousNames">The names that the trigger had before.</param>
    public DmSqlServerTrigger(
        string triggerName,
        DmSqlServerTriggerTiming timing,
        DmSqlServerTriggerEvents events,
        string? body,
        string? executeAs = null,
        bool isNotForReplication = false,
        bool isEnabled = true,
        IEnumerable<string>? previousNames = null
    )
        : base(triggerName, body is null ? null : Normalize(body, triggerName), previousNames)
    {
        if ("SELF".Equals(executeAs, StringComparison.OrdinalIgnoreCase))
        {
            throw new ArgumentException($"Give the name of the user instead of SELF for trigger '{Name}'.", nameof(executeAs));
        }

        if (events == DmSqlServerTriggerEvents.None)
        {
            throw new ArgumentException($"Trigger '{Name}' has no event.", nameof(events));
        }

        Timing = timing;
        Events = events;
        ExecuteAs = DmSqlServerFunction.ReadExecuteAs(executeAs);
        IsNotForReplication = isNotForReplication;
        IsEnabled = isEnabled;
    }

    /// <inheritdoc/>
    public override DbProviderType ProviderType => DbProviderType.SqlServer;

    /// <summary>
    /// Gets when the trigger runs.
    /// </summary>
    public DmSqlServerTriggerTiming Timing { get; }

    /// <summary>
    /// Gets what the trigger runs for.
    /// </summary>
    public DmSqlServerTriggerEvents Events { get; }

    /// <summary>
    /// Gets the user whose permissions the body runs with: <c>OWNER</c> or the name of a user. Without it, those of the current user.
    /// </summary>
    public string? ExecuteAs { get; }

    /// <summary>
    /// Gets a value indicating whether changes by replication do not run the trigger.
    /// </summary>
    public bool IsNotForReplication { get; }

    /// <summary>
    /// Gets a value indicating whether the trigger is on.
    /// </summary>
    public bool IsEnabled { get; }

    /// <inheritdoc/>
    internal override IEnumerable<KeyValuePair<string, string?>> GetFeatures() =>
        [
            new("timing", Timing == DmSqlServerTriggerTiming.After ? "AFTER" : "INSTEAD OF"),
            new("events", Describe(Events)),
            new("body", Body),
            new("permissions", ExecuteAs),
            new("replication", IsNotForReplication ? "NOT FOR REPLICATION" : null),
            new("enabled or not", IsEnabled ? null : "disabled"),
        ];
}

namespace MJCZone.DapperMatic.Models;

/// <summary>
/// A trigger on a SQLite table.
/// </summary>
/// <remarks>
/// SQLite runs a trigger for each row. <c>NEW</c> and <c>OLD</c> are that row, and the body cannot change it. The name of a trigger is
/// unique in its database.
/// </remarks>
public sealed class DmSqliteTrigger : DmProviderTrigger
{
    /// <summary>
    /// Initializes a new instance of the <see cref="DmSqliteTrigger"/> class.
    /// </summary>
    /// <param name="triggerName">The name of the trigger.</param>
    /// <param name="timing">When the trigger runs.</param>
    /// <param name="triggerEvent">What the trigger runs for.</param>
    /// <param name="body">The body: one or more <c>INSERT</c>, <c>UPDATE</c>, <c>DELETE</c> or <c>SELECT</c> statements.</param>
    /// <param name="when">The condition for running the trigger, such as <c>OLD.total IS NOT NEW.total</c>.</param>
    /// <param name="updateOf">The columns that an <c>UPDATE</c> must set to run the trigger. Without them, every <c>UPDATE</c> does.</param>
    /// <param name="previousNames">The names that the trigger had before.</param>
    public DmSqliteTrigger(
        string triggerName,
        DmSqliteTriggerTiming timing,
        DmSqliteTriggerEvent triggerEvent,
        string body,
        string? when = null,
        IEnumerable<string>? updateOf = null,
        IEnumerable<string>? previousNames = null
    )
        : base(triggerName, EndStatement(Normalize(body, triggerName)), previousNames)
    {
        Timing = timing;
        Event = triggerEvent;
        When = string.IsNullOrWhiteSpace(when) ? null : when.Trim();
        UpdateOf = [.. updateOf ?? []];
    }

    /// <inheritdoc/>
    public override DbProviderType ProviderType => DbProviderType.Sqlite;

    /// <summary>
    /// Gets when the trigger runs.
    /// </summary>
    public DmSqliteTriggerTiming Timing { get; }

    /// <summary>
    /// Gets what the trigger runs for.
    /// </summary>
    public DmSqliteTriggerEvent Event { get; }

    /// <summary>
    /// Gets the condition for running the trigger, such as <c>OLD.total IS NOT NEW.total</c>.
    /// </summary>
    public string? When { get; }

    /// <summary>
    /// Gets the columns that an <c>UPDATE</c> must set to run the trigger. Without them, every <c>UPDATE</c> does.
    /// </summary>
    public IReadOnlyList<string> UpdateOf { get; }

    /// <inheritdoc/>
    internal override IEnumerable<KeyValuePair<string, string?>> GetFeatures() =>
        [
            new("timing", Timing.ToString().ToUpperInvariant()),
            new("event", Describe(Event)),
            new("columns", UpdateOf.Count == 0 ? null : string.Join(", ", UpdateOf)),
            new("condition", When),
            new("body", Body),
        ];
}

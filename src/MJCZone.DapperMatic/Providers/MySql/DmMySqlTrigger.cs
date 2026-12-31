namespace MJCZone.DapperMatic.Models;

/// <summary>
/// A trigger on a MySQL or MariaDB table.
/// </summary>
/// <remarks>
/// MySQL runs a trigger for each row. <c>NEW</c> and <c>OLD</c> are that row. The name of a trigger is unique in its database. Triggers for
/// the same event run in the order in which they were created.
/// </remarks>
public sealed class DmMySqlTrigger : DmProviderTrigger
{
    /// <summary>
    /// Initializes a new instance of the <see cref="DmMySqlTrigger"/> class.
    /// </summary>
    /// <param name="triggerName">The name of the trigger.</param>
    /// <param name="timing">When the trigger runs.</param>
    /// <param name="events">What the trigger runs for.</param>
    /// <param name="body">The body. DapperMatic writes <c>BEGIN</c> and <c>END</c> around it.</param>
    /// <param name="updateOf">The columns that an <c>UPDATE</c> must set to run the trigger. Only MariaDB 12.0 and later have this.</param>
    /// <param name="previousNames">The names that the trigger had before.</param>
    public DmMySqlTrigger(
        string triggerName,
        DmMySqlTriggerTiming timing,
        DmMySqlTriggerEvents events,
        string body,
        IEnumerable<string>? updateOf = null,
        IEnumerable<string>? previousNames = null
    )
        : base(triggerName, EndStatement(WithoutBlock(Normalize(body, triggerName)), "BEGIN"), previousNames)
    {
        if (events == DmMySqlTriggerEvents.None)
        {
            throw new ArgumentException($"Trigger '{Name}' has no event.", nameof(events));
        }

        Timing = timing;
        Events = events;
        UpdateOf = [.. updateOf ?? []];
    }

    /// <inheritdoc/>
    public override DbProviderType ProviderType => DbProviderType.MySql;

    /// <summary>
    /// Gets when the trigger runs.
    /// </summary>
    public DmMySqlTriggerTiming Timing { get; }

    /// <summary>
    /// Gets what the trigger runs for.
    /// </summary>
    public DmMySqlTriggerEvents Events { get; }

    /// <summary>
    /// Gets the columns that an <c>UPDATE</c> must set to run the trigger. Only MariaDB 12.0 and later have this.
    /// </summary>
    public IReadOnlyList<string> UpdateOf { get; }

    /// <summary>
    /// Gets the statement that created a stored trigger.
    /// </summary>
    internal string? StoredStatement { get; init; }

    /// <summary>
    /// Gets the account whose permissions a stored trigger has, in quotes, or null for the account that creates the trigger.
    /// </summary>
    internal string? StoredDefiner { get; init; }

    /// <summary>
    /// Gets the SQL mode in which a stored trigger was created, and in which its text has to be read.
    /// </summary>
    internal string? StoredSqlMode { get; init; }

    /// <summary>
    /// Gets the SQL mode of the session that read a stored trigger.
    /// </summary>
    internal string? SessionSqlMode { get; init; }

    /// <summary>
    /// Gets or sets the trigger that runs right after a stored one, or null when it is the last.
    /// </summary>
    internal string? NextTriggerName { get; set; }

    /// <inheritdoc/>
    internal override IEnumerable<KeyValuePair<string, string?>> GetFeatures() =>
        [
            new("timing", Timing.ToString().ToUpperInvariant()),
            new("events", Describe(Events)),
            new("columns", UpdateOf.Count == 0 ? null : string.Join(", ", UpdateOf)),
            new("body", Body),
        ];

    /// <summary>
    /// Copies the trigger, with the account that a stored one belongs to.
    /// </summary>
    /// <param name="stored">The stored trigger.</param>
    /// <returns>The copy.</returns>
    internal DmMySqlTrigger OwnedBy(DmMySqlTrigger stored) =>
        new(Name, Timing, Events, Body!, UpdateOf, PreviousNames) { StoredDefiner = stored.StoredDefiner };

    // The block that DapperMatic writes around a body
    private static string WithoutBlock(string body) =>
        body.Length >= "BEGIN\n\nEND".Length && body.StartsWith("BEGIN\n", StringComparison.Ordinal) && body.EndsWith("\nEND", StringComparison.Ordinal)
            ? body["BEGIN\n".Length..^"\nEND".Length].Trim()
            : body;
}

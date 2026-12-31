using MJCZone.DapperMatic.Providers.PostgreSql;

namespace MJCZone.DapperMatic.Models;

/// <summary>
/// A trigger on a PostgreSQL table.
/// </summary>
/// <remarks>
/// PostgreSQL runs a trigger for each row, unless <see cref="ForEachStatement"/> is set. <c>NEW</c> and <c>OLD</c> are that row.
/// DapperMatic writes the PL/pgSQL function that a trigger needs around the body. A body that starts with <c>DECLARE</c> or
/// <c>BEGIN</c> is used as it is.
/// </remarks>
public sealed class DmPostgreSqlTrigger : DmProviderTrigger
{
    /// <summary>
    /// Initializes a new instance of the <see cref="DmPostgreSqlTrigger"/> class.
    /// </summary>
    /// <param name="triggerName">The name of the trigger.</param>
    /// <param name="timing">When the trigger runs.</param>
    /// <param name="events">What the trigger runs for.</param>
    /// <param name="body">The body, in PL/pgSQL. In a trigger that runs before the change, it returns <c>NEW</c>, or <c>NULL</c> to skip the row.</param>
    /// <param name="function">The function that the trigger calls instead of a body, such as <c>app.log_change</c>. Without a schema, it is in that of the table.</param>
    /// <param name="arguments">The arguments for the function, which it reads from <c>TG_ARGV</c>.</param>
    /// <param name="when">The condition for running the trigger, such as <c>OLD.total IS DISTINCT FROM NEW.total</c>.</param>
    /// <param name="updateOf">The columns that an <c>UPDATE</c> must set to run the trigger. Without them, every <c>UPDATE</c> does.</param>
    /// <param name="forEachStatement">Whether the trigger runs once for each statement, instead of once for each row.</param>
    /// <param name="oldTable">The name under which the body can read all old rows as a table.</param>
    /// <param name="newTable">The name under which the body can read all new rows as a table.</param>
    /// <param name="isConstraint">Whether this is a constraint trigger, which can wait until the end of the transaction.</param>
    /// <param name="isDeferrable">Whether a transaction can postpone a constraint trigger.</param>
    /// <param name="isInitiallyDeferred">Whether a constraint trigger waits until the end of the transaction by default.</param>
    /// <param name="isSecurityDefiner">Whether the body runs with the permissions of the owner of the function, instead of those of the current user. It then finds tables without a schema only in the schema of the table.</param>
    /// <param name="isEnabled">Whether the trigger is on.</param>
    /// <param name="previousNames">The names that the trigger had before.</param>
    public DmPostgreSqlTrigger(
        string triggerName,
        DmPostgreSqlTriggerTiming timing,
        DmPostgreSqlTriggerEvents events,
        string? body = null,
        string? function = null,
        IEnumerable<string>? arguments = null,
        string? when = null,
        IEnumerable<string>? updateOf = null,
        bool forEachStatement = false,
        string? oldTable = null,
        string? newTable = null,
        bool isConstraint = false,
        bool isDeferrable = false,
        bool isInitiallyDeferred = false,
        bool isSecurityDefiner = false,
        bool isEnabled = true,
        IEnumerable<string>? previousNames = null
    )
        : base(triggerName, body is null ? null : EndStatement(Normalize(body, triggerName), "BEGIN", "DECLARE"), previousNames)
    {
        if (Name.Length > 63)
        {
            // PostgreSQL would cut it off, and the trigger would never be found again under its own name
            throw new ArgumentException($"The trigger name '{Name}' is longer than 63 characters.", nameof(triggerName));
        }

        if (body is null == function is null)
        {
            throw new ArgumentException($"Trigger '{Name}' needs a body or a function, and cannot have both.", nameof(body));
        }

        if (function is not null && isSecurityDefiner)
        {
            throw new ArgumentException($"Trigger '{Name}' calls a function, which decides itself whose permissions it uses.", nameof(isSecurityDefiner));
        }

        if (events == DmPostgreSqlTriggerEvents.None)
        {
            throw new ArgumentException($"Trigger '{Name}' has no event.", nameof(events));
        }

        Timing = timing;
        Events = events;
        Function = string.IsNullOrWhiteSpace(function) ? null : function.Trim();
        Arguments = [.. arguments ?? []];
        When = string.IsNullOrWhiteSpace(when) ? null : when.Trim();
        UpdateOf = [.. updateOf ?? []];
        ForEachStatement = forEachStatement;
        OldTable = string.IsNullOrWhiteSpace(oldTable) ? null : oldTable.Trim();
        NewTable = string.IsNullOrWhiteSpace(newTable) ? null : newTable.Trim();
        IsConstraint = isConstraint;
        IsDeferrable = isDeferrable;
        IsInitiallyDeferred = isInitiallyDeferred;
        IsSecurityDefiner = isSecurityDefiner;
        IsEnabled = isEnabled;
    }

    /// <inheritdoc/>
    public override DbProviderType ProviderType => DbProviderType.PostgreSql;

    /// <summary>
    /// Gets when the trigger runs.
    /// </summary>
    public DmPostgreSqlTriggerTiming Timing { get; }

    /// <summary>
    /// Gets what the trigger runs for.
    /// </summary>
    public DmPostgreSqlTriggerEvents Events { get; }

    /// <summary>
    /// Gets the function that the trigger calls instead of a body, such as <c>app.log_change</c>. Without a schema, it is in that of the table.
    /// </summary>
    public string? Function { get; private set; }

    /// <summary>
    /// Gets the arguments for the function, which it reads from <c>TG_ARGV</c>.
    /// </summary>
    public IReadOnlyList<string> Arguments { get; }

    /// <summary>
    /// Gets the condition for running the trigger, such as <c>OLD.total IS DISTINCT FROM NEW.total</c>.
    /// </summary>
    public string? When { get; private set; }

    /// <summary>
    /// Gets the columns that an <c>UPDATE</c> must set to run the trigger. Without them, every <c>UPDATE</c> does.
    /// </summary>
    public IReadOnlyList<string> UpdateOf { get; private set; }

    /// <summary>
    /// Gets a value indicating whether the trigger runs once for each statement, instead of once for each row.
    /// </summary>
    public bool ForEachStatement { get; }

    /// <summary>
    /// Gets the name under which the body can read all old rows as a table.
    /// </summary>
    public string? OldTable { get; private set; }

    /// <summary>
    /// Gets the name under which the body can read all new rows as a table.
    /// </summary>
    public string? NewTable { get; private set; }

    /// <summary>
    /// Gets a value indicating whether this is a constraint trigger, which can wait until the end of the transaction.
    /// </summary>
    public bool IsConstraint { get; }

    /// <summary>
    /// Gets a value indicating whether a transaction can postpone a constraint trigger.
    /// </summary>
    public bool IsDeferrable { get; }

    /// <summary>
    /// Gets a value indicating whether a constraint trigger waits until the end of the transaction by default.
    /// </summary>
    public bool IsInitiallyDeferred { get; }

    /// <summary>
    /// Gets a value indicating whether the body runs with the permissions of the owner of the function, instead of those of the current user. It then finds tables without a schema only in the schema of the table.
    /// </summary>
    public bool IsSecurityDefiner { get; }

    /// <summary>
    /// Gets a value indicating whether the trigger is on.
    /// </summary>
    public bool IsEnabled { get; }

    /// <summary>
    /// Gets the function that a stored trigger calls, or null for a declared one.
    /// </summary>
    internal PostgreSqlTriggerFunction? StoredFunction { get; init; }

    /// <summary>
    /// Gets the comment on a stored trigger, which the model does not have.
    /// </summary>
    internal string? StoredComment { get; init; }

    /// <inheritdoc/>
    internal override string? StoredSql => StoredFunction?.Source ?? Body;

    /// <summary>
    /// Copies the trigger, with its names and condition in the way that PostgreSQL has them.
    /// </summary>
    /// <param name="function">The function.</param>
    /// <param name="when">The condition.</param>
    /// <param name="updateOf">The columns.</param>
    /// <param name="oldTable">The name for the old rows.</param>
    /// <param name="newTable">The name for the new rows.</param>
    /// <returns>The copy.</returns>
    internal DmPostgreSqlTrigger AsStored(
        string? function,
        string? when,
        IReadOnlyList<string> updateOf,
        string? oldTable,
        string? newTable
    )
    {
        var copy = (DmPostgreSqlTrigger)MemberwiseClone();
        copy.Function = function;
        copy.When = when;
        copy.UpdateOf = updateOf;
        copy.OldTable = oldTable;
        copy.NewTable = newTable;
        return copy;
    }

    /// <inheritdoc/>
    internal override IEnumerable<KeyValuePair<string, string?>> GetFeatures() =>
        [
            new("timing", Timing.ToString().ToUpperInvariant()),
            new("events", Describe(Events)),
            new("columns", UpdateOf.Count == 0 ? null : string.Join(", ", UpdateOf)),
            new("condition", When),
            new("runs for each", ForEachStatement ? "statement" : "row"),
            new("old table", OldTable),
            new("new table", NewTable),
            new("constraint", IsConstraint ? DescribeDeferral() : null),
            new("function", Function),
            new("arguments", Arguments.Count == 0 ? null : string.Join('\0', Arguments)),
            new("body", Body),
            new("permissions", IsSecurityDefiner ? "owner" : null),
            new("enabled or not", IsEnabled ? null : "disabled"),
        ];

    private string DescribeDeferral() =>
        IsInitiallyDeferred ? "INITIALLY DEFERRED"
        : IsDeferrable ? "DEFERRABLE"
        : "NOT DEFERRABLE";
}

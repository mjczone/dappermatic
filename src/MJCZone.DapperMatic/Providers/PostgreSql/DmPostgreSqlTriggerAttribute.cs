using MJCZone.DapperMatic.Models;

namespace MJCZone.DapperMatic.DataAnnotations;

/// <summary>
/// Declares a trigger on a PostgreSQL table. The other databases ignore it.
/// </summary>
/// <remarks>
/// PostgreSQL runs a trigger for each row, unless <see cref="ForEachStatement"/> is set. <c>NEW</c> and <c>OLD</c> are that row.
/// DapperMatic writes the PL/pgSQL function that a trigger needs around the body. A body that starts with <c>DECLARE</c> or
/// <c>BEGIN</c> is used as it is.
/// The body is SQL, so it uses the names of columns, not of properties. <c>{schema}</c> stands for the schema of the table. Never put
/// text from a user in it.
/// </remarks>
[AttributeUsage(AttributeTargets.Class, AllowMultiple = true, Inherited = false)]
public sealed class DmPostgreSqlTriggerAttribute : DmProviderElementAttribute
{
    /// <summary>
    /// Initializes a new instance of the <see cref="DmPostgreSqlTriggerAttribute"/> class.
    /// </summary>
    /// <param name="triggerName">The name of the trigger.</param>
    /// <param name="timing">When the trigger runs.</param>
    /// <param name="events">What the trigger runs for.</param>
    /// <param name="body">The body, in PL/pgSQL. In a trigger that runs before the change, it returns <c>NEW</c>, or <c>NULL</c> to skip the row.</param>
    public DmPostgreSqlTriggerAttribute(
        string triggerName,
        DmPostgreSqlTriggerTiming timing,
        DmPostgreSqlTriggerEvents events,
        string body
    )
    {
        TriggerName = triggerName;
        Timing = timing;
        Events = events;
        Body = body;
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="DmPostgreSqlTriggerAttribute"/> class, for a trigger that calls the function in <see cref="Function"/>.
    /// </summary>
    /// <param name="triggerName">The name of the trigger.</param>
    /// <param name="timing">When the trigger runs.</param>
    /// <param name="events">What the trigger runs for.</param>
    public DmPostgreSqlTriggerAttribute(
        string triggerName,
        DmPostgreSqlTriggerTiming timing,
        DmPostgreSqlTriggerEvents events
    )
    {
        TriggerName = triggerName;
        Timing = timing;
        Events = events;
    }

    /// <summary>
    /// Gets the name of the trigger.
    /// </summary>
    public string TriggerName { get; }

    /// <summary>
    /// Gets when the trigger runs.
    /// </summary>
    public DmPostgreSqlTriggerTiming Timing { get; }

    /// <summary>
    /// Gets what the trigger runs for.
    /// </summary>
    public DmPostgreSqlTriggerEvents Events { get; }

    /// <summary>
    /// Gets the SQL that the trigger runs.
    /// </summary>
    public string? Body { get; }

    /// <summary>
    /// Gets or sets the function that the trigger calls instead of a body, such as <c>app.log_change</c>. Without a schema, it is in that of the table.
    /// </summary>
    public string? Function { get; set; }

    /// <summary>
    /// Gets or sets the arguments for the function, which it reads from <c>TG_ARGV</c>.
    /// </summary>
    public string[]? Arguments { get; set; }

    /// <summary>
    /// Gets or sets the condition for running the trigger, such as <c>OLD.total IS DISTINCT FROM NEW.total</c>.
    /// </summary>
    public string? When { get; set; }

    /// <summary>
    /// Gets or sets the columns that an <c>UPDATE</c> must set to run the trigger. Without them, every <c>UPDATE</c> does.
    /// </summary>
    public string[]? UpdateOf { get; set; }

    /// <summary>
    /// Gets or sets a value indicating whether the trigger runs once for each statement, instead of once for each row.
    /// </summary>
    public bool ForEachStatement { get; set; }

    /// <summary>
    /// Gets or sets the name under which the body can read all old rows as a table.
    /// </summary>
    public string? OldTable { get; set; }

    /// <summary>
    /// Gets or sets the name under which the body can read all new rows as a table.
    /// </summary>
    public string? NewTable { get; set; }

    /// <summary>
    /// Gets or sets a value indicating whether this is a constraint trigger, which can wait until the end of the transaction.
    /// </summary>
    public bool IsConstraint { get; set; }

    /// <summary>
    /// Gets or sets a value indicating whether a transaction can postpone a constraint trigger.
    /// </summary>
    public bool IsDeferrable { get; set; }

    /// <summary>
    /// Gets or sets a value indicating whether a constraint trigger waits until the end of the transaction by default.
    /// </summary>
    public bool IsInitiallyDeferred { get; set; }

    /// <summary>
    /// Gets or sets a value indicating whether the body runs with the permissions of the owner of the function, instead of those of the current user. It then finds tables without a schema only in the schema of the table.
    /// </summary>
    public bool IsSecurityDefiner { get; set; }

    /// <summary>
    /// Gets or sets a value indicating whether the trigger is on.
    /// </summary>
    public bool IsEnabled { get; set; } = true;

    /// <summary>
    /// Gets or sets the names that the trigger had before. The migrator renames a trigger that still has one of them.
    /// </summary>
    public string[]? PreviousNames { get; set; }

    /// <inheritdoc/>
    public override IEnumerable<DmProviderElement> CreateElements(string tableName) =>
        [
            new DmPostgreSqlTrigger(
                TriggerName,
                Timing,
                Events,
                Body,
                Function,
                Arguments,
                When,
                UpdateOf,
                ForEachStatement,
                OldTable,
                NewTable,
                IsConstraint,
                IsDeferrable,
                IsInitiallyDeferred,
                IsSecurityDefiner,
                IsEnabled,
                PreviousNames
            ),
        ];
}

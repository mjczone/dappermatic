using MJCZone.DapperMatic.Models;

namespace MJCZone.DapperMatic.DataAnnotations;

/// <summary>
/// Declares a trigger on a SQLite table. The other databases ignore it.
/// </summary>
/// <remarks>
/// SQLite runs a trigger for each row. <c>NEW</c> and <c>OLD</c> are that row, and the body cannot change it. The name of a trigger is
/// unique in its database.
/// The body is SQL, so it uses the names of columns, not of properties. <c>{schema}</c> stands for the schema of the table. Never put
/// text from a user in it.
/// </remarks>
[AttributeUsage(AttributeTargets.Class, AllowMultiple = true, Inherited = false)]
public sealed class DmSqliteTriggerAttribute : DmProviderElementAttribute
{
    /// <summary>
    /// Initializes a new instance of the <see cref="DmSqliteTriggerAttribute"/> class.
    /// </summary>
    /// <param name="triggerName">The name of the trigger.</param>
    /// <param name="timing">When the trigger runs.</param>
    /// <param name="triggerEvent">What the trigger runs for.</param>
    /// <param name="body">The body: one or more <c>INSERT</c>, <c>UPDATE</c>, <c>DELETE</c> or <c>SELECT</c> statements.</param>
    public DmSqliteTriggerAttribute(
        string triggerName,
        DmSqliteTriggerTiming timing,
        DmSqliteTriggerEvent triggerEvent,
        string body
    )
    {
        TriggerName = triggerName;
        Timing = timing;
        Event = triggerEvent;
        Body = body;
    }

    /// <summary>
    /// Gets the name of the trigger.
    /// </summary>
    public string TriggerName { get; }

    /// <summary>
    /// Gets when the trigger runs.
    /// </summary>
    public DmSqliteTriggerTiming Timing { get; }

    /// <summary>
    /// Gets what the trigger runs for.
    /// </summary>
    public DmSqliteTriggerEvent Event { get; }

    /// <summary>
    /// Gets the SQL that the trigger runs.
    /// </summary>
    public string Body { get; }

    /// <summary>
    /// Gets or sets the condition for running the trigger, such as <c>OLD.total IS NOT NEW.total</c>.
    /// </summary>
    public string? When { get; set; }

    /// <summary>
    /// Gets or sets the columns that an <c>UPDATE</c> must set to run the trigger. Without them, every <c>UPDATE</c> does.
    /// </summary>
    public string[]? UpdateOf { get; set; }

    /// <summary>
    /// Gets or sets the names that the trigger had before. The migrator renames a trigger that still has one of them.
    /// </summary>
    public string[]? PreviousNames { get; set; }

    /// <inheritdoc/>
    public override IEnumerable<DmProviderElement> CreateElements(string tableName) =>
        [
            new DmSqliteTrigger(
                TriggerName,
                Timing,
                Event,
                Body,
                When,
                UpdateOf,
                PreviousNames
            ),
        ];
}

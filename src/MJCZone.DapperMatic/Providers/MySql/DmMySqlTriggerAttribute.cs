using MJCZone.DapperMatic.Models;

namespace MJCZone.DapperMatic.DataAnnotations;

/// <summary>
/// Declares a trigger on a MySQL or MariaDB table. The other databases ignore it.
/// </summary>
/// <remarks>
/// MySQL runs a trigger for each row. <c>NEW</c> and <c>OLD</c> are that row. The name of a trigger is unique in its database. Triggers for
/// the same event run in the order in which they were created.
/// The body is SQL, so it uses the names of columns, not of properties. <c>{schema}</c> stands for the schema of the table. Never put
/// text from a user in it.
/// </remarks>
[AttributeUsage(AttributeTargets.Class, AllowMultiple = true, Inherited = false)]
public sealed class DmMySqlTriggerAttribute : DmProviderElementAttribute
{
    /// <summary>
    /// Initializes a new instance of the <see cref="DmMySqlTriggerAttribute"/> class.
    /// </summary>
    /// <param name="triggerName">The name of the trigger.</param>
    /// <param name="timing">When the trigger runs.</param>
    /// <param name="events">What the trigger runs for.</param>
    /// <param name="body">The body. DapperMatic writes <c>BEGIN</c> and <c>END</c> around it.</param>
    public DmMySqlTriggerAttribute(
        string triggerName,
        DmMySqlTriggerTiming timing,
        DmMySqlTriggerEvents events,
        string body
    )
    {
        TriggerName = triggerName;
        Timing = timing;
        Events = events;
        Body = body;
    }

    /// <summary>
    /// Gets the name of the trigger.
    /// </summary>
    public string TriggerName { get; }

    /// <summary>
    /// Gets when the trigger runs.
    /// </summary>
    public DmMySqlTriggerTiming Timing { get; }

    /// <summary>
    /// Gets what the trigger runs for.
    /// </summary>
    public DmMySqlTriggerEvents Events { get; }

    /// <summary>
    /// Gets the SQL that the trigger runs.
    /// </summary>
    public string Body { get; }

    /// <summary>
    /// Gets or sets the columns that an <c>UPDATE</c> must set to run the trigger. Only MariaDB 12.0 and later have this.
    /// </summary>
    public string[]? UpdateOf { get; set; }

    /// <summary>
    /// Gets or sets the names that the trigger had before. The migrator renames a trigger that still has one of them.
    /// </summary>
    public string[]? PreviousNames { get; set; }

    /// <inheritdoc/>
    public override IEnumerable<DmProviderElement> CreateElements(string tableName) =>
        [
            new DmMySqlTrigger(
                TriggerName,
                Timing,
                Events,
                Body,
                UpdateOf,
                PreviousNames
            ),
        ];
}

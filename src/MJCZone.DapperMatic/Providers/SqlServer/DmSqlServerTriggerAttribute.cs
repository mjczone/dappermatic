using MJCZone.DapperMatic.Models;

namespace MJCZone.DapperMatic.DataAnnotations;

/// <summary>
/// Declares a trigger on a SQL Server table. The other databases ignore it.
/// </summary>
/// <remarks>
/// SQL Server runs a trigger once for each statement. The tables <c>inserted</c> and <c>deleted</c> have all changed rows, so the
/// body must work for any number of them, and also for none.
/// The body is SQL, so it uses the names of columns, not of properties. <c>{schema}</c> stands for the schema of the table. Never put
/// text from a user in it.
/// </remarks>
[AttributeUsage(AttributeTargets.Class, AllowMultiple = true, Inherited = false)]
public sealed class DmSqlServerTriggerAttribute : DmProviderElementAttribute
{
    /// <summary>
    /// Initializes a new instance of the <see cref="DmSqlServerTriggerAttribute"/> class.
    /// </summary>
    /// <param name="triggerName">The name of the trigger.</param>
    /// <param name="timing">When the trigger runs.</param>
    /// <param name="events">What the trigger runs for.</param>
    /// <param name="body">The body, in Transact-SQL.</param>
    public DmSqlServerTriggerAttribute(
        string triggerName,
        DmSqlServerTriggerTiming timing,
        DmSqlServerTriggerEvents events,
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
    public DmSqlServerTriggerTiming Timing { get; }

    /// <summary>
    /// Gets what the trigger runs for.
    /// </summary>
    public DmSqlServerTriggerEvents Events { get; }

    /// <summary>
    /// Gets the SQL that the trigger runs.
    /// </summary>
    public string Body { get; }

    /// <summary>
    /// Gets or sets the user whose permissions the body runs with: <c>OWNER</c> or the name of a user. Without it, those of the current user.
    /// </summary>
    public string? ExecuteAs { get; set; }

    /// <summary>
    /// Gets or sets a value indicating whether changes by replication do not run the trigger.
    /// </summary>
    public bool IsNotForReplication { get; set; }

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
            new DmSqlServerTrigger(
                TriggerName,
                Timing,
                Events,
                Body,
                ExecuteAs,
                IsNotForReplication,
                IsEnabled,
                PreviousNames
            ),
        ];
}

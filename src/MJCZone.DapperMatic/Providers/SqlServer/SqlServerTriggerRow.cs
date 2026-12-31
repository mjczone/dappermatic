namespace MJCZone.DapperMatic.Providers.SqlServer;

/// <summary>
/// One row of the query for the triggers of a table.
/// </summary>
internal sealed class SqlServerTriggerRow
{
    /// <summary>
    /// Gets or sets the name.
    /// </summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets the statement that created the trigger, or null when it is encrypted.
    /// </summary>
    public string? Definition { get; set; }

    /// <summary>
    /// Gets or sets a value indicating whether the trigger is off.
    /// </summary>
    public bool IsDisabled { get; set; }

    /// <summary>
    /// Gets or sets a value indicating whether the trigger runs instead of the statement.
    /// </summary>
    public bool IsInsteadOf { get; set; }

    /// <summary>
    /// Gets or sets a value indicating whether replication does not run the trigger.
    /// </summary>
    public bool IsNotForReplication { get; set; }

    /// <summary>
    /// Gets or sets the user whose permissions the trigger runs with.
    /// </summary>
    public string? ExecuteAs { get; set; }

    /// <summary>
    /// Gets or sets the events, separated by commas.
    /// </summary>
    public string Events { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets a value indicating whether the trigger was made the first or the last to run.
    /// </summary>
    public bool HasOrder { get; set; }
}

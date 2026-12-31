namespace MJCZone.DapperMatic.Providers.PostgreSql;

/// <summary>
/// One row of the query for the triggers of a table.
/// </summary>
internal sealed class PostgreSqlTriggerRow
{
    /// <summary>
    /// Gets or sets the name.
    /// </summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets the timing and events, as bits.
    /// </summary>
    public int Type { get; set; }

    /// <summary>
    /// Gets or sets the firing mode.
    /// </summary>
    public string Enabled { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets a value indicating whether this is a constraint trigger.
    /// </summary>
    public bool IsConstraint { get; set; }

    /// <summary>
    /// Gets or sets a value indicating whether a transaction can postpone the trigger.
    /// </summary>
    public bool IsDeferrable { get; set; }

    /// <summary>
    /// Gets or sets a value indicating whether the trigger waits until the end of the transaction.
    /// </summary>
    public bool IsInitiallyDeferred { get; set; }

    /// <summary>
    /// Gets or sets the name of the table with the old rows.
    /// </summary>
    public string? OldTable { get; set; }

    /// <summary>
    /// Gets or sets the name of the table with the new rows.
    /// </summary>
    public string? NewTable { get; set; }

    /// <summary>
    /// Gets or sets the arguments, in hexadecimal and each followed by a zero byte.
    /// </summary>
    public string Arguments { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets the columns of the UPDATE.
    /// </summary>
    public string? Columns { get; set; }

    /// <summary>
    /// Gets or sets the statement that creates the trigger.
    /// </summary>
    public string Definition { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets the schema of the function.
    /// </summary>
    public string FunctionSchema { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets the name of the function.
    /// </summary>
    public string FunctionName { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets the text of the function.
    /// </summary>
    public string FunctionSource { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets a value indicating whether the function runs with the permissions of its owner.
    /// </summary>
    public bool IsSecurityDefiner { get; set; }

    /// <summary>
    /// Gets or sets the names of the settings of the function that DapperMatic did not give it, or null.
    /// </summary>
    public string? FunctionSettings { get; set; }

    /// <summary>
    /// Gets or sets the comment on the trigger.
    /// </summary>
    public string? Comment { get; set; }

    /// <summary>
    /// Gets or sets the number of triggers that use the function.
    /// </summary>
    public int FunctionUses { get; set; }
}

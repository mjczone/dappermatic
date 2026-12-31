namespace MJCZone.DapperMatic.Providers.SqlServer;

/// <summary>
/// One row of the query for the predicates of a table.
/// </summary>
internal sealed class SqlServerPredicateRow
{
    /// <summary>
    /// Gets or sets the object ID of the policy.
    /// </summary>
    public int PolicyId { get; set; }

    /// <summary>
    /// Gets or sets the schema of the policy.
    /// </summary>
    public string PolicySchema { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets the name of the policy.
    /// </summary>
    public string PolicyName { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets a value indicating whether the policy is on.
    /// </summary>
    public bool IsEnabled { get; set; }

    /// <summary>
    /// Gets or sets a value indicating whether the policy has predicates on other tables.
    /// </summary>
    public bool CoversOtherTables { get; set; }

    /// <summary>
    /// Gets or sets the kind of predicate.
    /// </summary>
    public string Kind { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets the call of the function.
    /// </summary>
    public string PredicateDefinition { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets the object ID of the function.
    /// </summary>
    public int? FunctionId { get; set; }

    /// <summary>
    /// Gets or sets the schema of the function.
    /// </summary>
    public string? FunctionSchema { get; set; }

    /// <summary>
    /// Gets or sets the name of the function.
    /// </summary>
    public string? FunctionName { get; set; }

    /// <summary>
    /// Gets or sets the statement that created the function.
    /// </summary>
    public string? FunctionText { get; set; }
}

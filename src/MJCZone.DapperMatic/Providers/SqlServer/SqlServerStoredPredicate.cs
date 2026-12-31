namespace MJCZone.DapperMatic.Providers.SqlServer;

/// <summary>
/// One predicate of a security policy as SQL Server stores it.
/// </summary>
/// <param name="kind">What it does and for which command, such as <c>BLOCK AFTER INSERT</c>.</param>
/// <param name="definition">The call of the function.</param>
/// <param name="functionId">The object ID of the function, or null when it was not found.</param>
/// <param name="functionSchemaName">The schema of the function.</param>
/// <param name="functionName">The name of the function.</param>
/// <param name="functionText">The statement that created the function.</param>
/// <param name="condition">The condition in the function when DapperMatic created it; otherwise, null.</param>
internal sealed class SqlServerStoredPredicate(
    string kind,
    string definition,
    int? functionId,
    string? functionSchemaName,
    string? functionName,
    string? functionText,
    string? condition
)
{
    /// <summary>
    /// Gets what it does and for which command, such as <c>BLOCK AFTER INSERT</c>.
    /// </summary>
    public string Kind { get; } = kind;

    /// <summary>
    /// Gets the call of the function, without the parentheses that SQL Server puts around it.
    /// </summary>
    public string Definition { get; } =
        definition.StartsWith('(') && definition.EndsWith(')') ? definition[1..^1] : definition;

    /// <summary>
    /// Gets the object ID of the function, or null when it was not found.
    /// </summary>
    public int? FunctionId { get; } = functionId;

    /// <summary>
    /// Gets the schema of the function.
    /// </summary>
    public string? FunctionSchemaName { get; } = functionSchemaName;

    /// <summary>
    /// Gets the name of the function.
    /// </summary>
    public string? FunctionName { get; } = functionName;

    /// <summary>
    /// Gets the statement that created the function.
    /// </summary>
    public string? FunctionText { get; } = functionText;

    /// <summary>
    /// Gets the condition in the function when DapperMatic created it; otherwise, null.
    /// </summary>
    public string? Condition { get; } = condition;

    /// <summary>
    /// Gets the condition that a policy can be created with again. A function that DapperMatic did not create can only be called.
    /// </summary>
    public string DeclarableCondition => Condition ?? $"EXISTS (SELECT 1 FROM {Definition})";
}

namespace MJCZone.DapperMatic.Providers.PostgreSql;

/// <summary>
/// The function that a stored trigger calls.
/// </summary>
internal sealed class PostgreSqlTriggerFunction
{
    /// <summary>
    /// Gets the schema of the function.
    /// </summary>
    public required string SchemaName { get; init; }

    /// <summary>
    /// Gets the name of the function.
    /// </summary>
    public required string FunctionName { get; init; }

    /// <summary>
    /// Gets the text of the function.
    /// </summary>
    public required string Source { get; init; }

    /// <summary>
    /// Gets a value indicating whether DapperMatic created the function for this trigger, and no other trigger uses it.
    /// </summary>
    public bool IsOwn { get; init; }
}

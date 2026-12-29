namespace MJCZone.DapperMatic.Models;

/// <summary>
/// A PostgreSQL function that returns a session value, which policies compare rows with.
/// </summary>
/// <param name="schemaName">The schema.</param>
/// <param name="functionName">The name of the function.</param>
/// <param name="sessionValueName">The name of the session value.</param>
/// <param name="sqlType">The PostgreSQL type of the value.</param>
public sealed class DmPostgreSqlSessionValueFunction(
    string? schemaName,
    string functionName,
    string sessionValueName,
    string sqlType
)
{
    /// <summary>
    /// Gets the schema.
    /// </summary>
    public string? SchemaName { get; } = schemaName;

    /// <summary>
    /// Gets the name of the function.
    /// </summary>
    public string FunctionName { get; } = functionName;

    /// <summary>
    /// Gets the name of the session value, such as <c>app.organization_id</c>.
    /// </summary>
    public string SessionValueName { get; } = sessionValueName;

    /// <summary>
    /// Gets the PostgreSQL type of the value, such as <c>uuid</c>.
    /// </summary>
    public string SqlType { get; } = sqlType;
}

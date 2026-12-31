namespace MJCZone.DapperMatic.Models;

/// <summary>
/// A MySQL or MariaDB function that returns a session value, which filtered views compare rows with.
/// </summary>
/// <param name="schemaName">The schema. MySQL has none, so it is null.</param>
/// <param name="functionName">The name of the function.</param>
/// <param name="sessionValueName">The name of the session value.</param>
/// <param name="sqlType">The MySQL type of the value.</param>
public sealed class DmMySqlSessionValueFunction(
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
    /// Gets the name of the session value, such as <c>organization_id</c>.
    /// </summary>
    public string SessionValueName { get; } = sessionValueName;

    /// <summary>
    /// Gets the MySQL type of the value, such as <c>char(36)</c>.
    /// </summary>
    public string SqlType { get; } = sqlType;
}

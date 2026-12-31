namespace MJCZone.DapperMatic.Models;

/// <summary>
/// A function that runs in the database. Each database has its own model, because the SQL is different in each: see
/// <c>DmPostgreSqlFunction</c>, <c>DmSqlServerFunction</c> and <c>DmMySqlFunction</c>.
/// </summary>
/// <remarks>
/// The parameters, the result and the body are SQL that DapperMatic does not check. Never take them from a user.
/// <c>{schema}</c> in them stands for the schema of the function.
/// </remarks>
public abstract class DmProviderFunction
{
    /// <summary>
    /// Initializes a new instance of the <see cref="DmProviderFunction"/> class.
    /// </summary>
    /// <param name="schemaName">The schema of the function, or null for the default schema.</param>
    /// <param name="functionName">The name of the function.</param>
    /// <param name="returns">The type of the result.</param>
    /// <param name="body">The body, or null when the database does not show it.</param>
    /// <param name="parameters">The parameters, without the parentheses around them.</param>
    protected DmProviderFunction(string? schemaName, string functionName, string returns, string? body, string? parameters)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(functionName);
        ArgumentException.ThrowIfNullOrWhiteSpace(returns);
        if (body is not null && string.IsNullOrWhiteSpace(body))
        {
            throw new ArgumentException($"Function '{functionName}' has no body.", nameof(body));
        }

        SchemaName = string.IsNullOrWhiteSpace(schemaName) ? null : schemaName.Trim();
        FunctionName = functionName.Trim();
        Returns = returns.Trim();
        Body = body?.Replace("\r\n", "\n", StringComparison.Ordinal).Trim();
        Parameters = string.IsNullOrWhiteSpace(parameters) ? null : parameters.Trim();
    }

    /// <summary>
    /// Gets the database that has this function. The others ignore it.
    /// </summary>
    public abstract DbProviderType ProviderType { get; }

    /// <summary>
    /// Gets the schema of the function, or null for the default schema.
    /// </summary>
    public string? SchemaName { get; private set; }

    /// <summary>
    /// Gets the name of the function.
    /// </summary>
    public string FunctionName { get; private set; }

    /// <summary>
    /// Gets the parameters as they are written in SQL, without the parentheses around them, or null when there are none.
    /// </summary>
    public string? Parameters { get; }

    /// <summary>
    /// Gets the type of the result, as it is written in SQL after <c>RETURNS</c>.
    /// </summary>
    public string Returns { get; }

    /// <summary>
    /// Gets the body, or null when the database does not show it.
    /// </summary>
    public string? Body { get; }

    /// <summary>
    /// Gets a value indicating whether functions of the database can have one name, when their parameters differ.
    /// </summary>
    internal virtual bool CanShareName => false;

    /// <summary>
    /// Gets what the database has that this model cannot describe, or null. Such a function is never changed.
    /// </summary>
    internal string? OtherFeatures { get; init; }

    /// <summary>
    /// Returns the name of the function.
    /// </summary>
    /// <returns>The name, with its schema.</returns>
    public override string ToString() => SchemaName is null ? FunctionName : $"{SchemaName}.{FunctionName}";

    /// <summary>
    /// Gets everything that decides how the function works, by name.
    /// </summary>
    /// <returns>The names and the values. A value is null when it is the default.</returns>
    internal virtual IEnumerable<KeyValuePair<string, string?>> GetFacets() =>
        [new("parameters", Parameters), new("returns", Returns), new("body", Body)];

    /// <summary>
    /// Copies the function to another schema or name.
    /// </summary>
    /// <param name="schemaName">The schema.</param>
    /// <param name="functionName">The name.</param>
    /// <returns>The copy.</returns>
    internal DmProviderFunction WithName(string? schemaName, string functionName)
    {
        var copy = (DmProviderFunction)MemberwiseClone();
        copy.SchemaName = schemaName;
        copy.FunctionName = functionName;
        return copy;
    }
}

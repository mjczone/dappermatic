namespace MJCZone.DapperMatic.Providers.PostgreSql;

/// <summary>
/// What the catalog says about a function.
/// </summary>
internal sealed class PostgreSqlFunctionRow
{
    /// <summary>
    /// Gets or sets the number of the function in the catalog.
    /// </summary>
    public long Id { get; set; }

    /// <summary>
    /// Gets or sets the schema.
    /// </summary>
    public string SchemaName { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets the name.
    /// </summary>
    public string FunctionName { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets the types of the arguments, which are part of what identifies the function.
    /// </summary>
    public string IdentityArguments { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets the parameters, with their defaults.
    /// </summary>
    public string Parameters { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets the type of the result.
    /// </summary>
    public string Returns { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets the body.
    /// </summary>
    public string Body { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets the language.
    /// </summary>
    public string Language { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets the letter for what the function promises about its result.
    /// </summary>
    public string Volatility { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets the letter for its use in a parallel query.
    /// </summary>
    public string Parallel { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets a value indicating whether a null argument gives a null result.
    /// </summary>
    public bool IsStrict { get; set; }

    /// <summary>
    /// Gets or sets a value indicating whether it runs with the permissions of its owner.
    /// </summary>
    public bool IsSecurityDefiner { get; set; }

    /// <summary>
    /// Gets or sets the search path, or null.
    /// </summary>
    public string? SearchPath { get; set; }

    /// <summary>
    /// Gets or sets what the model cannot describe, or null.
    /// </summary>
    public string? OtherFeatures { get; set; }
}

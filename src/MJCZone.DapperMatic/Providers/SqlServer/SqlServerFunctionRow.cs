namespace MJCZone.DapperMatic.Providers.SqlServer;

/// <summary>
/// What the catalog says about a function.
/// </summary>
internal sealed class SqlServerFunctionRow
{
    /// <summary>
    /// Gets or sets the schema.
    /// </summary>
    public string SchemaName { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets the name.
    /// </summary>
    public string FunctionName { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets the statement that created the function, or null when it is encrypted.
    /// </summary>
    public string? Definition { get; set; }

    /// <summary>
    /// Gets or sets a value indicating whether what the function uses cannot change.
    /// </summary>
    public bool IsSchemaBound { get; set; }

    /// <summary>
    /// Gets or sets a value indicating whether a null argument gives a null result.
    /// </summary>
    public bool ReturnsNullOnNullInput { get; set; }

    /// <summary>
    /// Gets or sets a value indicating whether the function is compiled to machine code.
    /// </summary>
    public bool IsNativelyCompiled { get; set; }

    /// <summary>
    /// Gets or sets whose permissions it uses, or null for the caller.
    /// </summary>
    public string? ExecuteAs { get; set; }
}

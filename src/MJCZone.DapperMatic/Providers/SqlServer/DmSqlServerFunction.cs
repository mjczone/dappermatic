namespace MJCZone.DapperMatic.Models;

/// <summary>
/// A function of SQL Server.
/// </summary>
/// <remarks>
/// The parameters, the result and the body are SQL that DapperMatic does not check. Never take them from a user.
/// <c>{schema}</c> in them stands for the schema of the function.
/// </remarks>
public sealed class DmSqlServerFunction : DmProviderFunction
{
    /// <summary>
    /// Initializes a new instance of the <see cref="DmSqlServerFunction"/> class.
    /// </summary>
    /// <param name="schemaName">The schema of the function, or null for the default schema.</param>
    /// <param name="functionName">The name of the function.</param>
    /// <param name="returns">The type of the result, such as <c>int</c>. <c>TABLE</c> is for a function that is one query, and <c>@result TABLE (id int)</c> for one with several statements.</param>
    /// <param name="body">The statements of the function, without <c>BEGIN</c> and <c>END</c>. With <c>TABLE</c>, only the query.</param>
    /// <param name="parameters">The parameters as SQL, without the parentheses around them.</param>
    /// <param name="isSchemaBound">Whether SQL Server refuses to change what the function uses.</param>
    /// <param name="returnsNullOnNullInput">Whether the result is null as soon as one argument is null, without running the function.</param>
    /// <param name="executeAs">Whose permissions the function uses: <c>OWNER</c> or the name of a user. The default is the caller.</param>
    public DmSqlServerFunction(
        string? schemaName,
        string functionName,
        string returns,
        string body,
        string? parameters = null,
        bool isSchemaBound = false,
        bool returnsNullOnNullInput = false,
        string? executeAs = null
    )
        : base(schemaName, functionName, returns, body, parameters)
    {
        IsSchemaBound = isSchemaBound;
        ReturnsNullOnNullInput = returnsNullOnNullInput;
        ExecuteAs = ReadExecuteAs(executeAs);
    }

    /// <inheritdoc/>
    public override DbProviderType ProviderType => DbProviderType.SqlServer;

    /// <summary>
    /// Gets a value indicating whether SQL Server refuses to change what the function uses.
    /// </summary>
    public bool IsSchemaBound { get; }

    /// <summary>
    /// Gets a value indicating whether the result is null as soon as one argument is null, without running the function.
    /// </summary>
    public bool ReturnsNullOnNullInput { get; }

    /// <summary>
    /// Gets whose permissions the function uses: <c>OWNER</c> or the name of a user. The default is the caller.
    /// </summary>
    public string? ExecuteAs { get; }

    /// <summary>
    /// Gets the kind of the result: a value, the result of one query, or a table that statements fill. SQL Server cannot change
    /// one into another.
    /// </summary>
    internal string ResultKind =>
        Returns.StartsWith('@') ? "table variable"
        : Returns.Equals("TABLE", StringComparison.OrdinalIgnoreCase) ? "query"
        : "value";

    /// <summary>
    /// Describes a function whose body the database does not show.
    /// </summary>
    /// <param name="schemaName">The schema.</param>
    /// <param name="functionName">The name.</param>
    /// <param name="reason">What cannot be shown.</param>
    /// <returns>The function.</returns>
    internal static DmSqlServerFunction Unreadable(string? schemaName, string functionName, string reason) =>
        new(schemaName, functionName, "unknown", null!) { OtherFeatures = reason };

    /// <summary>
    /// Reads the name of a user, or one of the words that SQL Server has instead. The caller is the default.
    /// </summary>
    /// <param name="executeAs">The user or the word.</param>
    /// <returns>The user, <c>OWNER</c>, or null for the caller.</returns>
    internal static string? ReadExecuteAs(string? executeAs) =>
        string.IsNullOrWhiteSpace(executeAs) || executeAs.Trim().Equals("CALLER", StringComparison.OrdinalIgnoreCase) ? null
        : executeAs.Trim().Equals("OWNER", StringComparison.OrdinalIgnoreCase) ? "OWNER"
        : executeAs.Trim();

    /// <inheritdoc/>
    internal override IEnumerable<KeyValuePair<string, string?>> GetFacets() =>
        [
            .. base.GetFacets(),
            new("schema bound", IsSchemaBound ? "yes" : null),
            new("null on null input", ReturnsNullOnNullInput ? "yes" : null),
            new("permissions", ExecuteAs),
        ];
}

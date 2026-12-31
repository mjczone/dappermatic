namespace MJCZone.DapperMatic.Models;

/// <summary>
/// A function of PostgreSQL.
/// </summary>
/// <remarks>
/// The parameters, the result and the body are SQL that DapperMatic does not check. Never take them from a user.
/// <c>{schema}</c> in them stands for the schema of the function.
/// </remarks>
public sealed class DmPostgreSqlFunction : DmProviderFunction
{
    /// <summary>
    /// Initializes a new instance of the <see cref="DmPostgreSqlFunction"/> class.
    /// </summary>
    /// <param name="schemaName">The schema of the function, or null for the default schema.</param>
    /// <param name="functionName">The name of the function.</param>
    /// <param name="returns">The type of the result, such as <c>integer</c>, <c>SETOF app.users</c> or <c>TABLE(id integer)</c>.</param>
    /// <param name="body">The body, without the quotes around it.</param>
    /// <param name="parameters">The parameters as SQL, without the parentheses around them.</param>
    /// <param name="language">The language of the body: <c>sql</c>, <c>plpgsql</c>, or another one that is installed.</param>
    /// <param name="volatility">What the function promises about its result.</param>
    /// <param name="isStrict">Whether the result is null as soon as one argument is null, without running the function.</param>
    /// <param name="isSecurityDefiner">Whether the function runs with the permissions of its owner. Give it a <paramref name="searchPath"/> too.</param>
    /// <param name="parallel">Whether PostgreSQL can use the function in a parallel query.</param>
    /// <param name="searchPath">The schemas in which the function finds tables, separated by commas, such as <c>app, pg_temp</c>.</param>
    public DmPostgreSqlFunction(
        string? schemaName,
        string functionName,
        string returns,
        string body,
        string? parameters = null,
        string language = "sql",
        DmPostgreSqlFunctionVolatility volatility = DmPostgreSqlFunctionVolatility.Volatile,
        bool isStrict = false,
        bool isSecurityDefiner = false,
        DmPostgreSqlFunctionParallel parallel = DmPostgreSqlFunctionParallel.Unsafe,
        string? searchPath = null
    )
        : base(schemaName, functionName, returns, body, parameters)
    {
        Language = language;
        Volatility = volatility;
        IsStrict = isStrict;
        IsSecurityDefiner = isSecurityDefiner;
        Parallel = parallel;
        SearchPath = string.IsNullOrWhiteSpace(searchPath) ? null : searchPath.Trim();
    }

    /// <inheritdoc/>
    public override DbProviderType ProviderType => DbProviderType.PostgreSql;

    /// <summary>
    /// Gets the language of the body: <c>sql</c>, <c>plpgsql</c>, or another one that is installed.
    /// </summary>
    public string Language { get; }

    /// <summary>
    /// Gets what the function promises about its result.
    /// </summary>
    public DmPostgreSqlFunctionVolatility Volatility { get; }

    /// <summary>
    /// Gets a value indicating whether the result is null as soon as one argument is null, without running the function.
    /// </summary>
    public bool IsStrict { get; }

    /// <summary>
    /// Gets a value indicating whether the function runs with the permissions of its owner. Give it a <see cref="SearchPath"/> too.
    /// </summary>
    public bool IsSecurityDefiner { get; }

    /// <summary>
    /// Gets whether PostgreSQL can use the function in a parallel query.
    /// </summary>
    public DmPostgreSqlFunctionParallel Parallel { get; }

    /// <summary>
    /// Gets the schemas in which the function finds tables, separated by commas, such as <c>app, pg_temp</c>.
    /// </summary>
    public string? SearchPath { get; }

    /// <inheritdoc/>
    internal override bool CanShareName => true;

    /// <summary>
    /// Gets the types of the arguments as PostgreSQL identifies the function by them, or null for a declared function.
    /// </summary>
    internal string? StoredArguments { get; init; }

    /// <summary>
    /// Gets the number of the function in the catalog, or 0 for a declared function.
    /// </summary>
    internal long StoredId { get; init; }

    /// <inheritdoc/>
    internal override IEnumerable<KeyValuePair<string, string?>> GetFacets() =>
        [
            .. base.GetFacets(),
            new("language", Language.ToLowerInvariant()),
            new("volatility", Volatility == DmPostgreSqlFunctionVolatility.Volatile ? null : Volatility.ToString()),
            new("strict", IsStrict ? "yes" : null),
            new("permissions", IsSecurityDefiner ? "owner" : null),
            new("parallel", Parallel == DmPostgreSqlFunctionParallel.Unsafe ? null : Parallel.ToString()),
            new("search path", SearchPath),
        ];
}

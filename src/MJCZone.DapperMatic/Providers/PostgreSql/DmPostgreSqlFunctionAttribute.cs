using MJCZone.DapperMatic.Models;

namespace MJCZone.DapperMatic.DataAnnotations;

/// <summary>
/// Describes a function of PostgreSQL with a class. The other databases ignore it.
/// </summary>
/// <remarks>
/// The parameters, the result and the body are SQL that DapperMatic does not check. <c>{schema}</c> in them stands for the schema
/// of the function.
/// </remarks>
/// <example>
/// [DmPostgreSqlFunction("full_name", "text", "SELECT first || ' ' || last", parameters: "first text, last text",
///     volatility: DmPostgreSqlFunctionVolatility.Immutable)]
/// public class FullName { }
/// </example>
[AttributeUsage(AttributeTargets.Class, AllowMultiple = true, Inherited = false)]
public sealed class DmPostgreSqlFunctionAttribute : DmProviderFunctionAttribute
{
    private readonly DmPostgreSqlFunction _function;

    /// <summary>
    /// Initializes a new instance of the <see cref="DmPostgreSqlFunctionAttribute"/> class.
    /// </summary>
    /// <param name="functionName">The name of the function.</param>
    /// <param name="returns">The type of the result, such as <c>integer</c>, <c>SETOF app.users</c> or <c>TABLE(id integer)</c>.</param>
    /// <param name="body">The body, without the quotes around it.</param>
    /// <param name="parameters">The parameters as SQL, without the parentheses around them.</param>
    /// <param name="schemaName">The schema of the function, or null for the default schema.</param>
    /// <param name="language">The language of the body: <c>sql</c>, <c>plpgsql</c>, or another one that is installed.</param>
    /// <param name="volatility">What the function promises about its result.</param>
    /// <param name="isStrict">Whether the result is null as soon as one argument is null, without running the function.</param>
    /// <param name="isSecurityDefiner">Whether the function runs with the permissions of its owner. Give it a <paramref name="searchPath"/> too.</param>
    /// <param name="parallel">Whether PostgreSQL can use the function in a parallel query.</param>
    /// <param name="searchPath">The schemas in which the function finds tables, separated by commas, such as <c>app, pg_temp</c>.</param>
    public DmPostgreSqlFunctionAttribute(
        string functionName,
        string returns,
        string body,
        string? parameters = null,
        string? schemaName = null,
        string language = "sql",
        DmPostgreSqlFunctionVolatility volatility = DmPostgreSqlFunctionVolatility.Volatile,
        bool isStrict = false,
        bool isSecurityDefiner = false,
        DmPostgreSqlFunctionParallel parallel = DmPostgreSqlFunctionParallel.Unsafe,
        string? searchPath = null
    ) =>
        _function = new DmPostgreSqlFunction(
            schemaName,
            functionName,
            returns,
            body,
            parameters,
            language,
            volatility,
            isStrict,
            isSecurityDefiner,
            parallel,
            searchPath
        );

    /// <inheritdoc/>
    public override DmProviderFunction ToFunction() => _function;
}

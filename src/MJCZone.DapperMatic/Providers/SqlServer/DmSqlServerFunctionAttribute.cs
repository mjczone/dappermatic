using MJCZone.DapperMatic.Models;

namespace MJCZone.DapperMatic.DataAnnotations;

/// <summary>
/// Describes a function of SQL Server with a class. The other databases ignore it.
/// </summary>
/// <remarks>
/// The parameters, the result and the body are SQL that DapperMatic does not check. <c>{schema}</c> in them stands for the schema
/// of the function.
/// </remarks>
/// <example>
/// [DmSqlServerFunction("full_name", "nvarchar(200)", "RETURN @first + N' ' + @last",
///     parameters: "@first nvarchar(100), @last nvarchar(100)")]
/// public class FullName { }
/// </example>
[AttributeUsage(AttributeTargets.Class, AllowMultiple = true, Inherited = false)]
public sealed class DmSqlServerFunctionAttribute : DmProviderFunctionAttribute
{
    private readonly DmSqlServerFunction _function;

    /// <summary>
    /// Initializes a new instance of the <see cref="DmSqlServerFunctionAttribute"/> class.
    /// </summary>
    /// <param name="functionName">The name of the function.</param>
    /// <param name="returns">The type of the result, such as <c>int</c>. <c>TABLE</c> is for a function that is one query, and <c>@result TABLE (id int)</c> for one with several statements.</param>
    /// <param name="body">The statements of the function, without <c>BEGIN</c> and <c>END</c>. With <c>TABLE</c>, only the query.</param>
    /// <param name="parameters">The parameters as SQL, without the parentheses around them.</param>
    /// <param name="schemaName">The schema of the function, or null for the default schema.</param>
    /// <param name="isSchemaBound">Whether SQL Server refuses to change what the function uses.</param>
    /// <param name="returnsNullOnNullInput">Whether the result is null as soon as one argument is null, without running the function.</param>
    /// <param name="executeAs">Whose permissions the function uses: <c>OWNER</c> or the name of a user. The default is the caller.</param>
    public DmSqlServerFunctionAttribute(
        string functionName,
        string returns,
        string body,
        string? parameters = null,
        string? schemaName = null,
        bool isSchemaBound = false,
        bool returnsNullOnNullInput = false,
        string? executeAs = null
    ) =>
        _function = new DmSqlServerFunction(
            schemaName,
            functionName,
            returns,
            body,
            parameters,
            isSchemaBound,
            returnsNullOnNullInput,
            executeAs
        );

    /// <inheritdoc/>
    public override DmProviderFunction ToFunction() => _function;
}

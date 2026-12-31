using MJCZone.DapperMatic.Models;

namespace MJCZone.DapperMatic.DataAnnotations;

/// <summary>
/// Describes a function of MySQL or MariaDB with a class. The other databases ignore it.
/// </summary>
/// <remarks>
/// The parameters, the result and the body are SQL that DapperMatic does not check. <c>{schema}</c> in them stands for the schema
/// of the function.
/// </remarks>
/// <example>
/// [DmMySqlFunction("full_name", "varchar(200)", "RETURN CONCAT(first, ' ', last)",
///     parameters: "first varchar(100), last varchar(100)", isDeterministic: true)]
/// public class FullName { }
/// </example>
[AttributeUsage(AttributeTargets.Class, AllowMultiple = true, Inherited = false)]
public sealed class DmMySqlFunctionAttribute : DmProviderFunctionAttribute
{
    private readonly DmMySqlFunction _function;

    /// <summary>
    /// Initializes a new instance of the <see cref="DmMySqlFunctionAttribute"/> class.
    /// </summary>
    /// <param name="functionName">The name of the function.</param>
    /// <param name="returns">The type of the result, such as <c>varchar(100)</c>.</param>
    /// <param name="body">The body: a <c>RETURN</c> statement, or several statements.</param>
    /// <param name="parameters">The parameters as SQL, without the parentheses around them.</param>
    /// <param name="schemaName">The schema of the function, or null for the default schema.</param>
    /// <param name="isDeterministic">Whether the result is always the same for the same arguments.</param>
    /// <param name="dataAccess">What the function does with data.</param>
    /// <param name="isSecurityInvoker">Whether the function uses the permissions of the user that calls it. The default is those of the user that created it.</param>
    /// <param name="comment">A comment.</param>
    public DmMySqlFunctionAttribute(
        string functionName,
        string returns,
        string body,
        string? parameters = null,
        string? schemaName = null,
        bool isDeterministic = false,
        DmMySqlFunctionDataAccess dataAccess = DmMySqlFunctionDataAccess.ContainsSql,
        bool isSecurityInvoker = false,
        string? comment = null
    ) =>
        _function = new DmMySqlFunction(
            schemaName,
            functionName,
            returns,
            body,
            parameters,
            isDeterministic,
            dataAccess,
            isSecurityInvoker,
            comment
        );

    /// <inheritdoc/>
    public override DmProviderFunction ToFunction() => _function;
}

namespace MJCZone.DapperMatic.Models;

/// <summary>
/// A function of MySQL or MariaDB.
/// </summary>
/// <remarks>
/// The parameters, the result and the body are SQL that DapperMatic does not check. Never take them from a user.
/// <c>{schema}</c> in them stands for the schema of the function.
/// </remarks>
public sealed class DmMySqlFunction : DmProviderFunction
{
    /// <summary>
    /// Initializes a new instance of the <see cref="DmMySqlFunction"/> class.
    /// </summary>
    /// <param name="schemaName">The schema of the function, or null for the default schema.</param>
    /// <param name="functionName">The name of the function.</param>
    /// <param name="returns">The type of the result, such as <c>varchar(100)</c>.</param>
    /// <param name="body">The body: a <c>RETURN</c> statement, or several statements.</param>
    /// <param name="parameters">The parameters as SQL, without the parentheses around them.</param>
    /// <param name="isDeterministic">Whether the result is always the same for the same arguments.</param>
    /// <param name="dataAccess">What the function does with data.</param>
    /// <param name="isSecurityInvoker">Whether the function uses the permissions of the user that calls it. The default is those of the user that created it.</param>
    /// <param name="comment">A comment.</param>
    public DmMySqlFunction(
        string? schemaName,
        string functionName,
        string returns,
        string body,
        string? parameters = null,
        bool isDeterministic = false,
        DmMySqlFunctionDataAccess dataAccess = DmMySqlFunctionDataAccess.ContainsSql,
        bool isSecurityInvoker = false,
        string? comment = null
    )
        : base(schemaName, functionName, returns, body, parameters)
    {
        IsDeterministic = isDeterministic;
        DataAccess = dataAccess;
        IsSecurityInvoker = isSecurityInvoker;
        Comment = string.IsNullOrWhiteSpace(comment) ? null : comment.Trim();
    }

    /// <inheritdoc/>
    public override DbProviderType ProviderType => DbProviderType.MySql;

    /// <summary>
    /// Gets a value indicating whether the result is always the same for the same arguments.
    /// </summary>
    public bool IsDeterministic { get; }

    /// <summary>
    /// Gets what the function does with data.
    /// </summary>
    public DmMySqlFunctionDataAccess DataAccess { get; }

    /// <summary>
    /// Gets a value indicating whether the function uses the permissions of the user that calls it. The default is those of the user that created it.
    /// </summary>
    public bool IsSecurityInvoker { get; }

    /// <summary>
    /// Gets a comment.
    /// </summary>
    public string? Comment { get; }

    /// <summary>
    /// Gets the account that a stored function belongs to, in quotes, or null for the account that creates the function.
    /// </summary>
    internal string? StoredDefiner { get; init; }

    /// <summary>
    /// Gets the SQL mode in which a stored function was created, and in which its text has to be read.
    /// </summary>
    internal string? StoredSqlMode { get; init; }

    /// <summary>
    /// Describes a function whose body the database does not show.
    /// </summary>
    /// <param name="schemaName">The schema.</param>
    /// <param name="functionName">The name.</param>
    /// <param name="reason">What cannot be shown.</param>
    /// <returns>The function.</returns>
    internal static DmMySqlFunction Unreadable(string? schemaName, string functionName, string reason) =>
        new(schemaName, functionName, "unknown", null!) { OtherFeatures = reason };

    /// <summary>
    /// Copies the function, with the account that a stored one belongs to.
    /// </summary>
    /// <param name="stored">The stored function.</param>
    /// <returns>The copy.</returns>
    internal DmMySqlFunction OwnedBy(DmMySqlFunction stored) =>
        new(SchemaName, FunctionName, Returns, Body!, Parameters, IsDeterministic, DataAccess, IsSecurityInvoker, Comment)
        {
            StoredDefiner = stored?.StoredDefiner,
        };

    /// <inheritdoc/>
    internal override IEnumerable<KeyValuePair<string, string?>> GetFacets() =>
        [
            .. base.GetFacets(),
            new("deterministic", IsDeterministic ? "yes" : null),
            new("data access", DataAccess == DmMySqlFunctionDataAccess.ContainsSql ? null : DataAccess.ToString()),
            new("permissions", IsSecurityInvoker ? "invoker" : null),
            new("comment", Comment),
        ];
}

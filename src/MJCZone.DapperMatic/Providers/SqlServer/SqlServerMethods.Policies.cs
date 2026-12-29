using System.Data;
using System.Text.RegularExpressions;
using MJCZone.DapperMatic.Models;

namespace MJCZone.DapperMatic.Providers.SqlServer;

public partial class SqlServerMethods
{
    /// <summary>
    /// What SQL Server calls each condition of a policy, and what its function is named, in the order of
    /// <see cref="DmSqlServerPolicy.FromDatabase"/>.
    /// </summary>
    private static readonly (string Kind, string Suffix, Func<DmSqlServerPolicy, string?> Condition)[] _predicates =
    [
        ("FILTER", "_filter", p => p.Filter),
        ("BLOCK", "_block", p => p.Block),
        ("BLOCK AFTER INSERT", "_block_insert", p => p.BlockInsert),
        ("BLOCK AFTER UPDATE", "_block_update", p => p.BlockUpdate),
        ("BLOCK BEFORE UPDATE", "_block_update_before", p => p.BlockUpdateBefore),
        ("BLOCK BEFORE DELETE", "_block_delete", p => p.BlockDelete),
    ];

    /// <inheritdoc/>
    public virtual async Task<bool> DoesPolicyExistAsync(
        IDbConnection db,
        string? schemaName,
        string tableName,
        string policyName,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    ) => await GetPolicyAsync(db, schemaName, tableName, policyName, tx, cancellationToken).ConfigureAwait(false) is not null;

    /// <inheritdoc/>
    public virtual async Task<DmSqlServerPolicy?> GetPolicyAsync(
        IDbConnection db,
        string? schemaName,
        string tableName,
        string policyName,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    ) =>
        (
            await GetStoredPolicyAsync(db, schemaName, tableName, policyName, tx, cancellationToken).ConfigureAwait(false)
        )?.Policy;

    /// <inheritdoc/>
    public virtual async Task<List<string>> GetPolicyNamesAsync(
        IDbConnection db,
        string? schemaName,
        string tableName,
        string? policyNameFilter = null,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    ) =>
        [
            .. (
                await GetPoliciesAsync(db, schemaName, tableName, policyNameFilter, tx, cancellationToken).ConfigureAwait(false)
            ).Select(p => p.Name),
        ];

    /// <inheritdoc/>
    public virtual async Task<List<DmSqlServerPolicy>> GetPoliciesAsync(
        IDbConnection db,
        string? schemaName,
        string tableName,
        string? policyNameFilter = null,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    ) =>
        [
            .. (
                await GetStoredPoliciesAsync(db, schemaName, tableName, policyNameFilter, tx, cancellationToken)
                    .ConfigureAwait(false)
            ).Select(p => p.Policy),
        ];

    /// <inheritdoc/>
    public virtual async Task<bool> CreatePolicyIfNotExistsAsync(
        IDbConnection db,
        string? schemaName,
        string tableName,
        DmSqlServerPolicy policy,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        ArgumentNullException.ThrowIfNull(policy);
        if (await DoesPolicyExistAsync(db, schemaName, tableName, policy.Name, tx, cancellationToken).ConfigureAwait(false))
        {
            return false;
        }

        var columns = await GetPolicyColumnsAsync(db, schemaName, tableName, tx, cancellationToken).ConfigureAwait(false);
        await ExecuteTogetherAsync(
                db,
                GetPolicyCreationStatements(schemaName, tableName, tableName, policy, columns),
                tx,
                cancellationToken
            )
            .ConfigureAwait(false);
        return true;
    }

    /// <inheritdoc/>
    public virtual Task<bool> CreatePolicyIfNotExistsAsync(
        IDbConnection db,
        string? schemaName,
        string tableName,
        string policyName,
        string? filter,
        string? block = null,
        string? blockInsert = null,
        string? blockUpdate = null,
        string? blockUpdateBefore = null,
        string? blockDelete = null,
        bool isEnabled = true,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    ) =>
        CreatePolicyIfNotExistsAsync(
            db,
            schemaName,
            tableName,
            new DmSqlServerPolicy(policyName, filter, block, blockInsert, blockUpdate, blockUpdateBefore, blockDelete, isEnabled),
            tx,
            cancellationToken
        );

    /// <inheritdoc/>
    public virtual async Task<bool> AlterPolicyIfExistsAsync(
        IDbConnection db,
        string? schemaName,
        string tableName,
        DmSqlServerPolicy policy,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        ArgumentNullException.ThrowIfNull(policy);
        if (
            await GetStoredPolicyAsync(db, schemaName, tableName, policy.Name, tx, cancellationToken).ConfigureAwait(false)
            is not { } stored
        )
        {
            return false;
        }

        var columns = await GetPolicyColumnsAsync(db, schemaName, tableName, tx, cancellationToken).ConfigureAwait(false);
        await ExecuteTogetherAsync(
                db,
                [
                    .. GetPolicyDropStatements(stored),
                    .. GetPolicyCreationStatements(schemaName, tableName, tableName, policy, columns),
                ],
                tx,
                cancellationToken
            )
            .ConfigureAwait(false);
        return true;
    }

    /// <inheritdoc/>
    public virtual async Task<bool> SetPolicyEnabledIfExistsAsync(
        IDbConnection db,
        string? schemaName,
        string tableName,
        string policyName,
        bool isEnabled,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        if (
            await GetStoredPolicyAsync(db, schemaName, tableName, policyName, tx, cancellationToken).ConfigureAwait(false)
            is not { } stored
        )
        {
            return false;
        }

        await ExecuteAsync(
                db,
                SqlSetPolicyEnabled(stored.SchemaName, stored.Policy.Name, isEnabled),
                tx: tx,
                cancellationToken: cancellationToken
            )
            .ConfigureAwait(false);
        return true;
    }

    /// <inheritdoc/>
    public virtual async Task<bool> RenamePolicyIfExistsAsync(
        IDbConnection db,
        string? schemaName,
        string tableName,
        string policyName,
        string newPolicyName,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(newPolicyName);
        if (
            await GetStoredPolicyAsync(db, schemaName, tableName, policyName, tx, cancellationToken).ConfigureAwait(false)
            is not { } stored
        )
        {
            return false;
        }

        var columns = await GetPolicyColumnsAsync(db, schemaName, tableName, tx, cancellationToken).ConfigureAwait(false);
        await ExecuteTogetherAsync(
                db,
                GetPolicyRenameStatements(schemaName, tableName, tableName, stored, newPolicyName, columns),
                tx,
                cancellationToken
            )
            .ConfigureAwait(false);
        return true;
    }

    /// <inheritdoc/>
    public virtual async Task<bool> DropPolicyIfExistsAsync(
        IDbConnection db,
        string? schemaName,
        string tableName,
        string policyName,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        if (
            await GetStoredPolicyAsync(db, schemaName, tableName, policyName, tx, cancellationToken).ConfigureAwait(false)
            is not { } stored
        )
        {
            return false;
        }

        await ExecuteTogetherAsync(db, GetPolicyDropStatements(stored), tx, cancellationToken).ConfigureAwait(false);
        return true;
    }

    /// <inheritdoc/>
    /// <remarks>
    /// SQL Server refuses while a policy protects the table, so the policies that are only for this table go along with it, as
    /// they do on PostgreSQL.
    /// </remarks>
    public override async Task<bool> DropTableIfExistsAsync(
        IDbConnection db,
        string? schemaName,
        string tableName,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        var stored = await GetStoredPoliciesAsync(db, schemaName, tableName, null, tx, cancellationToken).ConfigureAwait(false);
        var own = stored.Where(p => !p.CoversOtherTables).ToList();
        if (own.Count == 0)
        {
            return await base.DropTableIfExistsAsync(db, schemaName, tableName, tx, cancellationToken).ConfigureAwait(false);
        }

        // In one transaction, so that a table that cannot be dropped keeps its policies
        async Task<bool> DropAsync(IDbTransaction? transaction)
        {
            await ExecuteTogetherAsync(db, [.. own.SelectMany(GetPolicyDropStatements)], transaction, cancellationToken)
                .ConfigureAwait(false);
            return await base.DropTableIfExistsAsync(db, schemaName, tableName, transaction, cancellationToken)
                .ConfigureAwait(false);
        }

        return await InTransactionAsync(db, tx, DropAsync, cancellationToken: cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// Creates the statements that create a policy and its functions. Conditions that are the same share one function.
    /// </summary>
    /// <param name="schemaName">Schema name.</param>
    /// <param name="tableName">Table name.</param>
    /// <param name="conditionTableName">The name that the conditions can use for the table.</param>
    /// <param name="policy">The policy.</param>
    /// <param name="columns">The columns of the table.</param>
    /// <returns>The statements.</returns>
    protected virtual List<string> GetPolicyCreationStatements(
        string? schemaName,
        string tableName,
        string conditionTableName,
        DmSqlServerPolicy policy,
        IReadOnlyList<(string Name, string SqlType, string? Collation)> columns
    )
    {
        ArgumentNullException.ThrowIfNull(policy);
        var functions = new Dictionary<string, string>(StringComparer.Ordinal);
        var statements = new List<string>();
        var predicates = new List<(string Kind, string Call)>();
        foreach (var (kind, suffix, getCondition) in _predicates)
        {
            if (getCondition(policy) is not { } condition)
            {
                continue;
            }

            var used = GetColumnsInCondition(condition, columns);
            if (!functions.TryGetValue(condition, out var functionName))
            {
                functionName = NormalizeName(policy.Name) + suffix;
                functions[condition] = functionName;
                statements.Add(SqlCreatePolicyFunction(schemaName, functionName, conditionTableName, condition, used));
            }

            predicates.Add((kind, SqlCallPolicyFunction(schemaName, functionName, used)));
        }

        statements.Add(SqlCreatePolicy(schemaName, tableName, policy, predicates));
        return statements;
    }

    /// <summary>
    /// Creates the statements that rename a policy. A policy that DapperMatic created is created again, because its functions
    /// are named after it, and SQL Server does not rename a function that a policy uses.
    /// </summary>
    private List<string> GetPolicyRenameStatements(
        string? schemaName,
        string tableName,
        string conditionTableName,
        SqlServerStoredPolicy stored,
        string newPolicyName,
        IReadOnlyList<(string Name, string SqlType, string? Collation)> columns
    ) =>
        stored.CoversOtherTables || stored.Predicates.Any(p => p.Condition is null)
            ? [SqlRenamePolicy(stored.SchemaName, stored.Policy.Name, newPolicyName)]
            :
            [
                .. GetPolicyDropStatements(stored),
                .. GetPolicyCreationStatements(
                    schemaName,
                    tableName,
                    conditionTableName,
                    stored.Policy.WithName(newPolicyName),
                    columns
                ),
            ];

    /// <summary>
    /// Creates the statements that drop a policy, with the functions that were created for it.
    /// </summary>
    /// <param name="stored">The policy.</param>
    /// <returns>The statements.</returns>
    /// <exception cref="InvalidOperationException">The policy also protects other tables.</exception>
    private List<string> GetPolicyDropStatements(SqlServerStoredPolicy stored) =>
        stored.CoversOtherTables
            ? throw new InvalidOperationException(
                $"Policy '{stored.SchemaName}.{stored.Policy.Name}' also protects other tables. Change it with ALTER SECURITY POLICY."
            )
            :
            [
                SqlDropPolicy(stored.SchemaName, stored.Policy.Name),
                .. stored.OwnFunctions.Select(f => SqlDropPolicyFunction(f.SchemaName, f.Name)),
            ];

    private async Task<SqlServerStoredPolicy?> GetStoredPolicyAsync(
        IDbConnection db,
        string? schemaName,
        string tableName,
        string policyName,
        IDbTransaction? tx,
        CancellationToken cancellationToken
    )
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(policyName);
        var stored = await GetStoredPoliciesAsync(db, schemaName, tableName, null, tx, cancellationToken).ConfigureAwait(false);
        return FindPolicy(stored, policyName);
    }

    private async Task<List<SqlServerStoredPolicy>> GetStoredPoliciesAsync(
        IDbConnection db,
        string? schemaName,
        string tableName,
        string? policyNameFilter,
        IDbTransaction? tx,
        CancellationToken cancellationToken
    )
    {
        var (sql, parameters) = SqlGetPolicies(schemaName, tableName, policyNameFilter);
        var rows = await QueryAsync<SqlServerPredicateRow>(db, sql, parameters, tx: tx, cancellationToken: cancellationToken)
            .ConfigureAwait(false);
        if (rows.Count == 0)
        {
            return [];
        }

        // A function that DapperMatic created for the policy is one also when a predicate no longer calls it
        (sql, parameters) = SqlGetPolicyFunctions(rows.Select(r => r.PolicyId).Distinct(), _predicates.Select(p => p.Suffix));
        var functions = await QueryAsync<(int PolicyId, int Id, string SchemaName, string Name, string Text)>(
                db,
                sql,
                parameters,
                tx: tx,
                cancellationToken: cancellationToken
            )
            .ConfigureAwait(false);
        return
        [
            .. rows.GroupBy(r => r.PolicyId)
                .Select(g =>
                {
                    var policy = g.First();
                    var predicates = g.Select(r => new SqlServerStoredPredicate(
                            r.Kind,
                            r.PredicateDefinition,
                            r.FunctionId,
                            r.FunctionSchema,
                            r.FunctionName,
                            r.FunctionText,
                            r.FunctionText is not null && PolicyFunction().Match(r.FunctionText) is { Success: true } match
                                ? match.Groups["condition"].Value
                                : null
                        ))
                        .ToList();
                    return new SqlServerStoredPolicy(
                        DmSqlServerPolicy.FromDatabase(
                            policy.PolicyName,
                            [
                                .. _predicates.Select(p =>
                                    predicates.Find(s => s.Kind == p.Kind) is { } found ? found.Condition ?? found.Definition : null
                                ),
                            ],
                            policy.IsEnabled
                        ),
                        policy.PolicyId,
                        policy.PolicySchema,
                        policy.CoversOtherTables,
                        predicates,
                        [
                            .. predicates
                                .Where(p => p.Condition is not null)
                                .Select(p => (p.FunctionId!.Value, p.FunctionSchemaName!, p.FunctionName!))
                                .Concat(
                                    functions
                                        .Where(f => f.PolicyId == g.Key && PolicyFunction().IsMatch(f.Text))
                                        .Select(f => (f.Id, f.SchemaName, f.Name))
                                )
                                .Distinct(),
                        ]
                    );
                }),
        ];
    }

    private async Task<List<(string Name, string SqlType, string? Collation)>> GetPolicyColumnsAsync(
        IDbConnection db,
        string? schemaName,
        string tableName,
        IDbTransaction? tx,
        CancellationToken cancellationToken
    )
    {
        var (sql, parameters) = SqlGetPolicyColumns(schemaName, tableName);
        var columns = await QueryAsync<(string Name, string SqlType, string? Collation)>(
                db,
                sql,
                parameters,
                tx: tx,
                cancellationToken: cancellationToken
            )
            .ConfigureAwait(false);
        return columns.Count > 0 ? columns : throw TableNotFound(schemaName, tableName);
    }

    /// <summary>
    /// Finds a policy by its exact name, which can have spaces when it was not created here, or else by the name DapperMatic
    /// gives it.
    /// </summary>
    private SqlServerStoredPolicy? FindPolicy(List<SqlServerStoredPolicy> stored, string policyName) =>
        stored.Find(p => p.Policy.Name == policyName)
        ?? stored.Find(p => p.Policy.Name.Equals(policyName, StringComparison.OrdinalIgnoreCase))
        ?? stored.Find(p => p.Policy.Name.Equals(NormalizeName(policyName), StringComparison.OrdinalIgnoreCase));

    /// <summary>
    /// Finds the columns of the table that a condition names. A name that turns out to belong to another table in the
    /// condition only adds a parameter that is not used.
    /// </summary>
    private static List<(string Name, string SqlType, string? Collation)> GetColumnsInCondition(
        string condition,
        IReadOnlyList<(string Name, string SqlType, string? Collation)> columns
    )
    {
        var names = SqlToken()
            .Matches(condition)
            .Select(m => m.Value)
            .Select(t =>
                t[0] switch
                {
                    '\'' => string.Empty,
                    '[' => t[1..^1].Replace("]]", "]", StringComparison.Ordinal),
                    '"' => t[1..^1].Replace("\"\"", "\"", StringComparison.Ordinal),
                    _ => t,
                }
            )
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        return [.. columns.Where(c => names.Contains(c.Name))];
    }

    /// <summary>
    /// Quotes a name exactly as it is stored. Unlike the names DapperMatic gives, it can have any character.
    /// </summary>
    private static string QuoteStoredName(string name) => $"[{name.Replace("]", "]]", StringComparison.Ordinal)}]";

    // Only a function in exactly the form of SqlCreatePolicyFunction
    [GeneratedRegex(
        @"\ACREATE FUNCTION \[[^\n]+\)\nRETURNS TABLE WITH SCHEMABINDING AS RETURN\nSELECT 1 AS allowed(?: FROM \(SELECT @[^\n]+\) AS \[[^\n]+\])?\nWHERE \((?<condition>.*)\)\z",
        RegexOptions.Singleline
    )]
    private static partial Regex PolicyFunction();

    // A literal, a quoted name or a plain name
    [GeneratedRegex(@"'(?:[^']|'')*'|\[(?:[^\]]|\]\])*\]|""(?:[^""]|"""")*""|[\p{L}_#][\w$#@]*")]
    private static partial Regex SqlToken();
}

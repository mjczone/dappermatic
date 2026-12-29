using System.Data;
using MJCZone.DapperMatic.Models;

namespace MJCZone.DapperMatic.Providers.PostgreSql;

public partial class PostgreSqlMethods
{
    /// <summary>
    /// The name PostgreSQL gives the schema of the session's temporary tables.
    /// </summary>
    private const string TemporarySchema = "pg_temp";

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
    public virtual async Task<DmPostgreSqlPolicy?> GetPolicyAsync(
        IDbConnection db,
        string? schemaName,
        string tableName,
        string policyName,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(policyName);
        var stored = await GetPoliciesAsync(db, schemaName, tableName, null, tx, cancellationToken).ConfigureAwait(false);
        return FindPolicy(stored, policyName);
    }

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
    public virtual async Task<List<DmPostgreSqlPolicy>> GetPoliciesAsync(
        IDbConnection db,
        string? schemaName,
        string tableName,
        string? policyNameFilter = null,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        var (sql, parameters) = SqlGetPolicies(schemaName, tableName, policyNameFilter);
        var rows = await QueryAsync<(
            string policy_name,
            string command,
            bool is_permissive,
            string? using_condition,
            string? check_condition,
            string[] roles
        )>(db, sql, parameters, tx: tx, cancellationToken: cancellationToken)
            .ConfigureAwait(false);
        return
        [
            .. rows.Select(r =>
                DmPostgreSqlPolicy.FromDatabase(
                    r.policy_name,
                    r.using_condition,
                    r.check_condition,
                    r.command switch
                    {
                        "r" => DmPostgreSqlPolicyCommand.Select,
                        "a" => DmPostgreSqlPolicyCommand.Insert,
                        "w" => DmPostgreSqlPolicyCommand.Update,
                        "d" => DmPostgreSqlPolicyCommand.Delete,
                        _ => DmPostgreSqlPolicyCommand.All,
                    },
                    r.roles,
                    !r.is_permissive
                )
            ),
        ];
    }

    /// <inheritdoc/>
    public virtual async Task<bool> CreatePolicyIfNotExistsAsync(
        IDbConnection db,
        string? schemaName,
        string tableName,
        DmPostgreSqlPolicy policy,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        ArgumentNullException.ThrowIfNull(policy);
        if (await DoesPolicyExistAsync(db, schemaName, tableName, policy.Name, tx, cancellationToken).ConfigureAwait(false))
        {
            return false;
        }

        var (isEnabled, _) = await GetRowSecurityAsync(db, schemaName, tableName, tx, cancellationToken).ConfigureAwait(false);
        List<string> statements = [SqlCreatePolicy(schemaName, tableName, policy)];
        if (!isEnabled)
        {
            statements.Add(SqlSetRowSecurity(schemaName, tableName, isEnabled: true));
        }

        await ExecuteTogetherAsync(db, statements, tx, cancellationToken).ConfigureAwait(false);
        return true;
    }

    /// <inheritdoc/>
    public virtual Task<bool> CreatePolicyIfNotExistsAsync(
        IDbConnection db,
        string? schemaName,
        string tableName,
        string policyName,
        string? @using,
        string? withCheck = null,
        DmPostgreSqlPolicyCommand command = DmPostgreSqlPolicyCommand.All,
        IEnumerable<string>? roles = null,
        bool isRestrictive = false,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    ) =>
        CreatePolicyIfNotExistsAsync(
            db,
            schemaName,
            tableName,
            new DmPostgreSqlPolicy(policyName, @using, withCheck, command, roles, isRestrictive),
            tx,
            cancellationToken
        );

    /// <inheritdoc/>
    public virtual async Task<bool> AlterPolicyIfExistsAsync(
        IDbConnection db,
        string? schemaName,
        string tableName,
        DmPostgreSqlPolicy policy,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        ArgumentNullException.ThrowIfNull(policy);
        if (
            await GetPolicyAsync(db, schemaName, tableName, policy.Name, tx, cancellationToken).ConfigureAwait(false)
            is not { } stored
        )
        {
            return false;
        }

        await ExecuteTogetherAsync(
                db,
                GetPolicyChangeStatements(schemaName, tableName, stored, stored.Name, policy),
                tx,
                cancellationToken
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
            await GetPolicyAsync(db, schemaName, tableName, policyName, tx, cancellationToken).ConfigureAwait(false)
            is not { } stored
        )
        {
            return false;
        }

        await ExecuteAsync(
                db,
                SqlRenamePolicy(schemaName, tableName, stored.Name, newPolicyName),
                tx: tx,
                cancellationToken: cancellationToken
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
            await GetPolicyAsync(db, schemaName, tableName, policyName, tx, cancellationToken).ConfigureAwait(false)
            is not { } stored
        )
        {
            return false;
        }

        await ExecuteAsync(
                db,
                SqlDropPolicy(schemaName, tableName, stored.Name),
                tx: tx,
                cancellationToken: cancellationToken
            )
            .ConfigureAwait(false);
        return true;
    }

    /// <inheritdoc/>
    public virtual async Task<(bool IsEnabled, bool IsForced)> GetRowSecurityAsync(
        IDbConnection db,
        string? schemaName,
        string tableName,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        var (sql, parameters) = SqlGetRowSecurity(schemaName, tableName);
        var rows = await QueryAsync<(bool is_enabled, bool is_forced)>(
                db,
                sql,
                parameters,
                tx: tx,
                cancellationToken: cancellationToken
            )
            .ConfigureAwait(false);
        return rows.Count > 0 ? rows[0] : throw TableNotFound(schemaName, tableName);
    }

    /// <inheritdoc/>
    public virtual async Task<bool> SetRowSecurityAsync(
        IDbConnection db,
        string? schemaName,
        string tableName,
        bool isEnabled,
        bool isForced = false,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        var current = await GetRowSecurityAsync(db, schemaName, tableName, tx, cancellationToken).ConfigureAwait(false);
        var statements = new List<string>();
        if (current.IsForced != isForced)
        {
            statements.Add(SqlForceRowSecurity(schemaName, tableName, isForced));
        }

        if (current.IsEnabled != isEnabled)
        {
            statements.Add(SqlSetRowSecurity(schemaName, tableName, isEnabled));
        }

        await ExecuteTogetherAsync(db, statements, tx, cancellationToken).ConfigureAwait(false);
        return statements.Count > 0;
    }

    /// <summary>
    /// Creates the statements that turn a stored policy into another one.
    /// </summary>
    /// <param name="schemaName">Schema name.</param>
    /// <param name="tableName">Table name.</param>
    /// <param name="stored">The stored policy.</param>
    /// <param name="currentName">The name it has by now, which differs from the stored one after a rename.</param>
    /// <param name="policy">The policy as it should be.</param>
    /// <returns>The statements.</returns>
    protected virtual List<string> GetPolicyChangeStatements(
        string? schemaName,
        string tableName,
        DmPostgreSqlPolicy stored,
        string currentName,
        DmPostgreSqlPolicy policy
    )
    {
        ArgumentNullException.ThrowIfNull(stored);
        ArgumentNullException.ThrowIfNull(policy);
        var canAlter =
            stored.Command == policy.Command
            && stored.IsRestrictive == policy.IsRestrictive
            && (stored.Using is null || policy.Using is not null)
            && (stored.WithCheck is null || policy.WithCheck is not null);
        return canAlter
            ? [SqlAlterPolicy(schemaName, tableName, currentName, policy)]
            : [SqlDropPolicy(schemaName, tableName, currentName), SqlCreatePolicy(schemaName, tableName, policy)];
    }

    /// <summary>
    /// Finds a policy by its exact name, which can have spaces when it was not created here, or else by the name DapperMatic
    /// gives it.
    /// </summary>
    private DmPostgreSqlPolicy? FindPolicy(List<DmPostgreSqlPolicy> stored, string policyName) =>
        stored.Find(p => p.Name == policyName)
        ?? stored.Find(p => p.Name.Equals(policyName, StringComparison.OrdinalIgnoreCase))
        ?? stored.Find(p => p.Name == NormalizeName(policyName));

    /// <summary>
    /// Runs statements in one transaction.
    /// </summary>
    private async Task ExecuteTogetherAsync(
        IDbConnection db,
        List<string> statements,
        IDbTransaction? tx,
        CancellationToken cancellationToken
    )
    {
        async Task<bool> RunAsync(IDbTransaction? transaction)
        {
            foreach (var sql in statements)
            {
                await ExecuteAsync(db, sql, tx: transaction, cancellationToken: cancellationToken).ConfigureAwait(false);
            }

            return true;
        }

        await (statements.Count > 1 ? InTransactionAsync(db, tx, RunAsync) : RunAsync(tx)).ConfigureAwait(false);
    }

    private InvalidOperationException TableNotFound(string? schemaName, string tableName) =>
        new($"Table {GetSchemaQualifiedIdentifierName(schemaName, tableName)} does not exist.");

    /// <summary>
    /// Quotes a name exactly as it is stored. Unlike the names DapperMatic gives, it can have any character.
    /// </summary>
    private static string QuoteStoredName(string name) => $"\"{name.Replace("\"", "\"\"", StringComparison.Ordinal)}\"";

    // PostgreSQL reserves only the lowercase name, so "Public" can be a real role
    private static bool IsPublicRole(string role) => role is "PUBLIC" or "public";

    /// <summary>
    /// Quotes a role. Roles are not created here, so their names are taken exactly.
    /// </summary>
    private static string QuoteRole(string role) => IsPublicRole(role) ? "PUBLIC" : QuoteStoredName(role);
}

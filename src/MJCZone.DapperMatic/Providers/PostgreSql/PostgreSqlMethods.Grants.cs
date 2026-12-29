using System.Data;
using MJCZone.DapperMatic.Models;

namespace MJCZone.DapperMatic.Providers.PostgreSql;

public partial class PostgreSqlMethods
{
    /// <inheritdoc/>
    public virtual async Task<bool> GrantAsync(
        IDbConnection db,
        string? schemaName,
        string tableName,
        string role,
        DmPostgreSqlTablePrivileges privileges,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        var (statements, _, _) = await GetGrantStatementsAsync(
                db,
                schemaName,
                tableName,
                new DmPostgreSqlGrant(role, privileges),
                tx,
                cancellationToken
            )
            .ConfigureAwait(false);
        await ExecuteTogetherAsync(db, statements, tx, cancellationToken).ConfigureAwait(false);
        return statements.Count > 0;
    }

    /// <inheritdoc/>
    public virtual async Task<bool> RevokeAsync(
        IDbConnection db,
        string? schemaName,
        string tableName,
        string role,
        DmPostgreSqlTablePrivileges privileges,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        var grant = new DmPostgreSqlGrant(role, privileges);
        var current = await GetPrivilegesAsync(db, schemaName, tableName, grant.Role, tx, cancellationToken).ConfigureAwait(false);
        if (!GetPrivilegeNames(privileges).Any(current.Privileges.Contains))
        {
            return false;
        }

        await ExecuteAsync(
                db,
                SqlRevoke(schemaName, tableName, grant.Role, privileges),
                tx: tx,
                cancellationToken: cancellationToken
            )
            .ConfigureAwait(false);
        return true;
    }

    /// <inheritdoc/>
    public virtual async Task<bool> RevokeAllInSchemaAsync(
        IDbConnection db,
        string? schemaName,
        string role,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(role);
        if (
            !await DoesSchemaExistAsync(db, NormalizeSchemaName(schemaName) ?? DefaultSchema, tx, cancellationToken)
                .ConfigureAwait(false)
            || (!IsPublicRole(role) && !await DoesRoleExistAsync(db, role, tx, cancellationToken).ConfigureAwait(false))
        )
        {
            return false;
        }

        await ExecuteTogetherAsync(db, SqlRevokeAllInSchema(schemaName, role), tx, cancellationToken).ConfigureAwait(false);
        return true;
    }

    /// <inheritdoc/>
    public virtual async Task<bool> DoesGrantExistAsync(
        IDbConnection db,
        string? schemaName,
        string tableName,
        string role,
        DmPostgreSqlTablePrivileges privileges,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        var grant = await GetGrantAsync(db, schemaName, tableName, role, tx, cancellationToken).ConfigureAwait(false);
        return grant is not null && grant.Privileges.HasFlag(new DmPostgreSqlGrant(role, privileges).Privileges);
    }

    /// <inheritdoc/>
    public virtual async Task<DmPostgreSqlGrant?> GetGrantAsync(
        IDbConnection db,
        string? schemaName,
        string tableName,
        string role,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(role);
        var name = IsPublicRole(role) ? "PUBLIC" : role;
        var grants = await GetGrantsAsync(db, schemaName, tableName, tx, cancellationToken).ConfigureAwait(false);
        return grants.Find(g => g.Role == name);
    }

    /// <inheritdoc/>
    public virtual async Task<List<DmPostgreSqlGrant>> GetGrantsAsync(
        IDbConnection db,
        string? schemaName,
        string tableName,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        var (sql, parameters) = SqlGetGrants(schemaName, tableName);
        var rows = await QueryAsync<(string? role_name, string[] privileges)>(
                db,
                sql,
                parameters,
                tx: tx,
                cancellationToken: cancellationToken
            )
            .ConfigureAwait(false);
        return
        [
            .. rows.Select(r =>
                    (
                        Role: r.role_name ?? "PUBLIC",
                        Privileges: Enum.GetValues<DmPostgreSqlTablePrivileges>()
                            .Where(p => r.privileges.Contains(p.ToString().ToUpperInvariant()))
                            .Aggregate(DmPostgreSqlTablePrivileges.None, (all, p) => all | p)
                    )
                )
                .Where(r => r.Privileges != DmPostgreSqlTablePrivileges.None)
                .Select(r => new DmPostgreSqlGrant(r.Role, r.Privileges)),
        ];
    }

    /// <summary>
    /// Creates the statements that give a role the permissions it is missing.
    /// </summary>
    /// <returns>The statements, what they give, and the permissions the role has on the table that are not in the grant.</returns>
    private async Task<(List<string> Statements, List<string> Missing, List<string> Extra)> GetGrantStatementsAsync(
        IDbConnection db,
        string? schemaName,
        string tableName,
        DmPostgreSqlGrant grant,
        IDbTransaction? tx,
        CancellationToken cancellationToken
    )
    {
        var current = await GetPrivilegesAsync(db, schemaName, tableName, grant.Role, tx, cancellationToken).ConfigureAwait(false);
        var statements = new List<string>();
        var missing = new List<string>();
        var privileges = GetPrivilegeNames(grant.Privileges);

        var missingPrivileges = privileges.Except(current.Privileges).ToList();
        if (missingPrivileges.Count > 0)
        {
            statements.Add(SqlGrant(schemaName, tableName, grant.Role, grant.Privileges));
            missing.AddRange(missingPrivileges);
        }

        if (!current.UsesSchema)
        {
            statements.Add(SqlGrantSchemaUsage(schemaName, grant.Role));
            missing.Add("USAGE on the schema");
        }

        if (grant.Privileges.HasFlag(DmPostgreSqlTablePrivileges.Insert))
        {
            foreach (var sequence in current.ClosedSequences)
            {
                statements.Add(SqlGrantSequenceUsage(schemaName, sequence, grant.Role));
                missing.Add($"USAGE on sequence {sequence}");
            }
        }

        return (statements, missing, current.IsOwner ? [] : [.. current.Privileges.Except(privileges)]);
    }

    private async Task<(bool IsOwner, string[] Privileges, bool UsesSchema, string[] ClosedSequences)> GetPrivilegesAsync(
        IDbConnection db,
        string? schemaName,
        string tableName,
        string role,
        IDbTransaction? tx,
        CancellationToken cancellationToken
    )
    {
        var (sql, parameters) = SqlGetPrivileges(schemaName, tableName, role);
        var rows = await QueryAsync<(bool is_owner, string[] privileges, bool uses_schema, string[] closed_sequences)>(
                db,
                sql,
                parameters,
                tx: tx,
                cancellationToken: cancellationToken
            )
            .ConfigureAwait(false);
        return rows.Count > 0 ? rows[0] : throw TableNotFound(schemaName, tableName);
    }

    private static List<string> GetPrivilegeNames(DmPostgreSqlTablePrivileges privileges) =>
        [
            .. new[]
            {
                DmPostgreSqlTablePrivileges.Select,
                DmPostgreSqlTablePrivileges.Insert,
                DmPostgreSqlTablePrivileges.Update,
                DmPostgreSqlTablePrivileges.Delete,
            }
                .Where(p => privileges.HasFlag(p))
                .Select(p => p.ToString().ToUpperInvariant()),
        ];
}

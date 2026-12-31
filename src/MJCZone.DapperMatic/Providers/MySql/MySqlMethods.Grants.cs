using System.Data;
using MJCZone.DapperMatic.Models;

namespace MJCZone.DapperMatic.Providers.MySql;

public partial class MySqlMethods
{
    /// <inheritdoc/>
    public virtual async Task<bool> GrantAsync(
        IDbConnection db,
        string? schemaName,
        string tableName,
        string role,
        DmMySqlTablePrivileges privileges,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        var grant = new DmMySqlGrant(role, privileges);
        if (
            await DoesGrantExistAsync(db, schemaName, tableName, grant.Role, privileges, tx, cancellationToken)
                .ConfigureAwait(false)
        )
        {
            return false;
        }

        await ExecuteAsync(
                db,
                SqlGrant(schemaName, tableName, grant.Role, privileges),
                tx: tx,
                cancellationToken: cancellationToken
            )
            .ConfigureAwait(false);
        return true;
    }

    /// <inheritdoc/>
    public virtual async Task<bool> RevokeAsync(
        IDbConnection db,
        string? schemaName,
        string tableName,
        string role,
        DmMySqlTablePrivileges privileges,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        var grant = new DmMySqlGrant(role, privileges);
        var current = await GetPermissionsAsync(db, schemaName, tableName, tx, cancellationToken).ConfigureAwait(false);
        var names = GetPrivilegeNames(privileges);
        if (!current.Exists(p => IsRole(p.Role, grant.Role) && names.Contains(p.Permission)))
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
    public virtual async Task<bool> DoesGrantExistAsync(
        IDbConnection db,
        string? schemaName,
        string tableName,
        string role,
        DmMySqlTablePrivileges privileges,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        var grant = await GetGrantAsync(db, schemaName, tableName, role, tx, cancellationToken).ConfigureAwait(false);
        return grant is not null && grant.Privileges.HasFlag(new DmMySqlGrant(role, privileges).Privileges);
    }

    /// <inheritdoc/>
    public virtual async Task<DmMySqlGrant?> GetGrantAsync(
        IDbConnection db,
        string? schemaName,
        string tableName,
        string role,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(role);
        var grants = await GetGrantsAsync(db, schemaName, tableName, tx, cancellationToken).ConfigureAwait(false);
        return grants.Find(g => IsRole(g.Role, role));
    }

    /// <inheritdoc/>
    public virtual async Task<List<DmMySqlGrant>> GetGrantsAsync(
        IDbConnection db,
        string? schemaName,
        string tableName,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    ) => ToGrants(await GetPermissionsAsync(db, schemaName, tableName, tx, cancellationToken).ConfigureAwait(false));

    /// <summary>
    /// Compares a declared grant with what the role has on the table or view.
    /// </summary>
    /// <returns>The permissions the role is missing, and those that are not in the grant.</returns>
    private async Task<(List<string> Missing, List<string> Extra)> GetGrantDifferencesAsync(
        IDbConnection db,
        string? schemaName,
        string tableName,
        string role,
        DmMySqlTablePrivileges privileges,
        IDbTransaction? tx,
        CancellationToken cancellationToken
    )
    {
        var current = (await GetPermissionsAsync(db, schemaName, tableName, tx, cancellationToken).ConfigureAwait(false))
            .Where(p => IsRole(p.Role, role))
            .Select(p => p.Permission)
            .ToList();
        var declared = GetPrivilegeNames(privileges);
        return ([.. declared.Except(current)], [.. current.Except(declared)]);
    }

    private async Task<List<(string Role, string Permission)>> GetPermissionsAsync(
        IDbConnection db,
        string? schemaName,
        string tableName,
        IDbTransaction? tx,
        CancellationToken cancellationToken
    )
    {
        var (sql, parameters) = SqlGetPermissions(schemaName, tableName);
        var rows = await QueryAsync<(string Grantee, string Permission)>(
                db,
                sql,
                parameters,
                tx: tx,
                cancellationToken: cancellationToken
            )
            .ConfigureAwait(false);
        return [.. rows.Select(r => (ParseGrantee(r.Grantee), r.Permission))];
    }

    private static List<DmMySqlGrant> ToGrants(
        List<(string Role, string Permission)> permissions
    ) =>
        [
            .. permissions
                .GroupBy(p => p.Role)
                .Select(g =>
                    (
                        Role: g.Key,
                        Privileges: ToPrivileges(g.Select(p => p.Permission))
                    )
                )
                .Where(r => r.Privileges != DmMySqlTablePrivileges.None)
                .Select(r => new DmMySqlGrant(r.Role, r.Privileges)),
        ];

    private static DmMySqlTablePrivileges ToPrivileges(IEnumerable<string> names) =>
        Enum.GetValues<DmMySqlTablePrivileges>()
            .Where(p => names.Contains(p.ToString().ToUpperInvariant()))
            .Aggregate(DmMySqlTablePrivileges.None, (all, p) => all | p);

    // Names of accounts are case sensitive, and every host is the default
    private static bool IsRole(string storedName, string role) => storedName == DmMySqlUser.WithoutAnyHost(role.Trim());

    /// <summary>
    /// Reads an account as INFORMATION_SCHEMA writes it: 'app'@'%', or 'app'@'' for a MariaDB role.
    /// </summary>
    private static string ParseGrantee(string grantee)
    {
        var at = grantee.LastIndexOf("'@'", StringComparison.Ordinal);
        if (at < 1)
        {
            return grantee.Trim('\'');
        }

        var host = grantee[(at + 3)..^1];
        return host.Length == 0 ? grantee[1..at] : DmMySqlUser.WithoutAnyHost($"{grantee[1..at]}@{host}");
    }

    private static List<string> GetPrivilegeNames(DmMySqlTablePrivileges privileges) =>
        [
            .. new[]
            {
                DmMySqlTablePrivileges.Select,
                DmMySqlTablePrivileges.Insert,
                DmMySqlTablePrivileges.Update,
                DmMySqlTablePrivileges.Delete,
            }
                .Where(p => privileges.HasFlag(p))
                .Select(p => p.ToString().ToUpperInvariant()),
        ];
}

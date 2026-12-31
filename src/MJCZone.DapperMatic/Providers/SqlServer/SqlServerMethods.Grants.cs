using System.Data;
using MJCZone.DapperMatic.Models;

namespace MJCZone.DapperMatic.Providers.SqlServer;

public partial class SqlServerMethods
{
    /// <inheritdoc/>
    public virtual async Task<bool> GrantAsync(
        IDbConnection db,
        string? schemaName,
        string tableName,
        string role,
        DmSqlServerTablePrivileges privileges,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        var grant = new DmSqlServerGrant(role, privileges);
        if (
            await DoesGrantExistAsync(db, schemaName, tableName, grant.Role, privileges, tx, cancellationToken)
                .ConfigureAwait(false)
        )
        {
            return false;
        }

        await ExecuteAsync(
                db,
                SqlChangePermissions("GRANT", schemaName, tableName, grant.Role, privileges),
                tx: tx,
                cancellationToken: cancellationToken
            )
            .ConfigureAwait(false);
        return true;
    }

    /// <inheritdoc/>
    public virtual async Task<bool> DenyAsync(
        IDbConnection db,
        string? schemaName,
        string tableName,
        string role,
        DmSqlServerTablePrivileges privileges,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        var denial = new DmSqlServerGrant(role, privileges);
        if (
            await DoesDenialExistAsync(db, schemaName, tableName, denial.Role, privileges, tx, cancellationToken)
                .ConfigureAwait(false)
        )
        {
            return false;
        }

        await ExecuteAsync(
                db,
                SqlChangePermissions("DENY", schemaName, tableName, denial.Role, privileges),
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
        DmSqlServerTablePrivileges privileges,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        var grant = new DmSqlServerGrant(role, privileges);
        var current = await GetPermissionsAsync(db, schemaName, tableName, tx, cancellationToken).ConfigureAwait(false);
        var names = GetPrivilegeNames(privileges);
        if (!current.Exists(p => IsRole(p.Role, grant.Role) && names.Contains(p.Permission)))
        {
            return false;
        }

        await ExecuteAsync(
                db,
                SqlChangePermissions("REVOKE", schemaName, tableName, grant.Role, privileges),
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
        DmSqlServerTablePrivileges privileges,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        var grant = await GetGrantAsync(db, schemaName, tableName, role, tx, cancellationToken).ConfigureAwait(false);
        return grant is not null && grant.Privileges.HasFlag(new DmSqlServerGrant(role, privileges).Privileges);
    }

    /// <inheritdoc/>
    public virtual async Task<DmSqlServerGrant?> GetGrantAsync(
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
    public virtual async Task<List<DmSqlServerGrant>> GetGrantsAsync(
        IDbConnection db,
        string? schemaName,
        string tableName,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    ) => ToGrants(await GetPermissionsAsync(db, schemaName, tableName, tx, cancellationToken).ConfigureAwait(false), isDenied: false);

    /// <inheritdoc/>
    public virtual async Task<bool> DoesDenialExistAsync(
        IDbConnection db,
        string? schemaName,
        string tableName,
        string role,
        DmSqlServerTablePrivileges privileges,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        var denial = await GetDenialAsync(db, schemaName, tableName, role, tx, cancellationToken).ConfigureAwait(false);
        return denial is not null && denial.Privileges.HasFlag(new DmSqlServerGrant(role, privileges).Privileges);
    }

    /// <inheritdoc/>
    public virtual async Task<DmSqlServerGrant?> GetDenialAsync(
        IDbConnection db,
        string? schemaName,
        string tableName,
        string role,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(role);
        var denials = await GetDenialsAsync(db, schemaName, tableName, tx, cancellationToken).ConfigureAwait(false);
        return denials.Find(g => IsRole(g.Role, role));
    }

    /// <inheritdoc/>
    public virtual async Task<List<DmSqlServerGrant>> GetDenialsAsync(
        IDbConnection db,
        string? schemaName,
        string tableName,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    ) => ToGrants(await GetPermissionsAsync(db, schemaName, tableName, tx, cancellationToken).ConfigureAwait(false), isDenied: true);

    /// <summary>
    /// Compares a declared grant with what the role has on the table.
    /// </summary>
    /// <returns>The permissions the role is missing, those that are not in the grant, and those of the grant that are denied.</returns>
    private async Task<(List<string> Missing, List<string> Extra, List<string> Denied)> GetGrantDifferencesAsync(
        IDbConnection db,
        string? schemaName,
        string tableName,
        DmSqlServerGrant grant,
        IDbTransaction? tx,
        CancellationToken cancellationToken
    )
    {
        var current = (await GetPermissionsAsync(db, schemaName, tableName, tx, cancellationToken).ConfigureAwait(false))
            .Where(p => IsRole(p.Role, grant.Role))
            .ToList();
        var given = current.Where(p => !p.IsDenied).Select(p => p.Permission).ToList();
        var denied = current.Where(p => p.IsDenied).Select(p => p.Permission).ToList();
        var privileges = GetPrivilegeNames(grant.Privileges);

        // GRANT would silently take a DENY away, and a denial is there on purpose
        return ([.. privileges.Except(given).Except(denied)], [.. given.Except(privileges)], [.. privileges.Intersect(denied)]);
    }

    private async Task<List<(string Role, string Permission, bool IsDenied)>> GetPermissionsAsync(
        IDbConnection db,
        string? schemaName,
        string tableName,
        IDbTransaction? tx,
        CancellationToken cancellationToken
    )
    {
        var (sql, parameters) = SqlGetPermissions(schemaName, tableName);
        return await QueryAsync<(string Role, string Permission, bool IsDenied)>(
                db,
                sql,
                parameters,
                tx: tx,
                cancellationToken: cancellationToken
            )
            .ConfigureAwait(false);
    }

    private static List<DmSqlServerGrant> ToGrants(
        List<(string Role, string Permission, bool IsDenied)> permissions,
        bool isDenied
    ) =>
        [
            .. permissions
                .Where(p => p.IsDenied == isDenied)
                .GroupBy(p => p.Role)
                .Select(g =>
                    (
                        Role: g.Key,
                        Privileges: ToPrivileges(g.Select(p => p.Permission))
                    )
                )
                .Where(r => r.Privileges != DmSqlServerTablePrivileges.None)
                .Select(r => new DmSqlServerGrant(r.Role, r.Privileges)),
        ];

    private static DmSqlServerTablePrivileges ToPrivileges(IEnumerable<string> names) =>
        Enum.GetValues<DmSqlServerTablePrivileges>()
            .Where(p => names.Contains(p.ToString().ToUpperInvariant()))
            .Aggregate(DmSqlServerTablePrivileges.None, (all, p) => all | p);

    private static bool IsRole(string storedName, string role) => storedName.Equals(role.Trim(), StringComparison.OrdinalIgnoreCase);

    private static List<string> GetPrivilegeNames(DmSqlServerTablePrivileges privileges) =>
        [
            .. new[]
            {
                DmSqlServerTablePrivileges.Select,
                DmSqlServerTablePrivileges.Insert,
                DmSqlServerTablePrivileges.Update,
                DmSqlServerTablePrivileges.Delete,
            }
                .Where(p => privileges.HasFlag(p))
                .Select(p => p.ToString().ToUpperInvariant()),
        ];
}

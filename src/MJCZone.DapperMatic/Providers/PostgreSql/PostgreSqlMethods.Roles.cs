using System.Data;
using MJCZone.DapperMatic.Models;

namespace MJCZone.DapperMatic.Providers.PostgreSql;

public partial class PostgreSqlMethods
{
    /// <inheritdoc/>
    public virtual async Task<bool> DoesRoleExistAsync(
        IDbConnection db,
        string roleName,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    ) => await GetRoleAsync(db, roleName, tx, cancellationToken).ConfigureAwait(false) is not null;

    /// <inheritdoc/>
    public virtual async Task<DmPostgreSqlRole?> GetRoleAsync(
        IDbConnection db,
        string roleName,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(roleName);
        var roles = await GetRolesAsync(db, null, tx, cancellationToken).ConfigureAwait(false);
        return roles.Find(r => r.Name == roleName);
    }

    /// <inheritdoc/>
    public virtual async Task<List<DmPostgreSqlRole>> GetRolesAsync(
        IDbConnection db,
        string? roleNameFilter = null,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        var (sql, parameters) = SqlGetRoles(roleNameFilter);
        var rows = await QueryAsync<(string role_name, bool can_login, bool bypasses_row_security, bool is_superuser)>(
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
                DmPostgreSqlRole.FromDatabase(r.role_name, r.can_login, r.bypasses_row_security, r.is_superuser)
            ),
        ];
    }

    /// <inheritdoc/>
    public virtual async Task<List<string>> GetRoleNamesAsync(
        IDbConnection db,
        string? roleNameFilter = null,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    ) => [.. (await GetRolesAsync(db, roleNameFilter, tx, cancellationToken).ConfigureAwait(false)).Select(r => r.Name)];

    /// <inheritdoc/>
    public virtual async Task<bool> CreateRoleIfNotExistsAsync(
        IDbConnection db,
        DmPostgreSqlRole role,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        ArgumentNullException.ThrowIfNull(role);
        if (await DoesRoleExistAsync(db, role.Name, tx, cancellationToken).ConfigureAwait(false))
        {
            return false;
        }

        await ExecuteAsync(db, SqlCreateRole(role), tx: tx, cancellationToken: cancellationToken).ConfigureAwait(false);
        return true;
    }

    /// <inheritdoc/>
    public virtual Task<bool> CreateRoleIfNotExistsAsync(
        IDbConnection db,
        string roleName,
        bool canLogin = false,
        string? password = null,
        bool bypassesRowSecurity = false,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    ) =>
        CreateRoleIfNotExistsAsync(
            db,
            new DmPostgreSqlRole(roleName, canLogin, password, bypassesRowSecurity),
            tx,
            cancellationToken
        );

    /// <inheritdoc/>
    public virtual async Task<bool> AlterRoleIfExistsAsync(
        IDbConnection db,
        DmPostgreSqlRole role,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        ArgumentNullException.ThrowIfNull(role);
        if (await GetRoleAsync(db, role.Name, tx, cancellationToken).ConfigureAwait(false) is not { } current)
        {
            return false;
        }

        await ExecuteAsync(db, SqlAlterRole(current, role), tx: tx, cancellationToken: cancellationToken).ConfigureAwait(false);
        return true;
    }

    /// <inheritdoc/>
    public virtual async Task<bool> RenameRoleIfExistsAsync(
        IDbConnection db,
        string roleName,
        string newRoleName,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        var renamed = new DmPostgreSqlRole(newRoleName);
        if (!await DoesRoleExistAsync(db, roleName, tx, cancellationToken).ConfigureAwait(false))
        {
            return false;
        }

        await ExecuteAsync(db, SqlRenameRole(roleName, renamed.Name), tx: tx, cancellationToken: cancellationToken)
            .ConfigureAwait(false);
        return true;
    }

    /// <inheritdoc/>
    public virtual async Task<bool> DropRoleIfExistsAsync(
        IDbConnection db,
        string roleName,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        if (!await DoesRoleExistAsync(db, roleName, tx, cancellationToken).ConfigureAwait(false))
        {
            return false;
        }

        await ExecuteAsync(db, SqlDropRole(roleName), tx: tx, cancellationToken: cancellationToken).ConfigureAwait(false);
        return true;
    }

    /// <inheritdoc/>
    public virtual async Task<bool> DoesRoleMemberExistAsync(
        IDbConnection db,
        string roleName,
        string memberName,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(memberName);
        var members = await GetRoleMemberNamesAsync(db, roleName, tx, cancellationToken).ConfigureAwait(false);
        return members.Contains(memberName, StringComparer.Ordinal);
    }

    /// <inheritdoc/>
    public virtual async Task<List<string>> GetRoleMemberNamesAsync(
        IDbConnection db,
        string roleName,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(roleName);
        var (sql, parameters) = SqlGetRoleMembers(roleName);
        return await QueryAsync<string>(db, sql, parameters, tx: tx, cancellationToken: cancellationToken).ConfigureAwait(false);
    }

    /// <inheritdoc/>
    public virtual async Task<bool> AddRoleMemberIfNotExistsAsync(
        IDbConnection db,
        string roleName,
        string memberName,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        if (await DoesRoleMemberExistAsync(db, roleName, memberName, tx, cancellationToken).ConfigureAwait(false))
        {
            return false;
        }

        await ExecuteAsync(db, SqlAddRoleMember(roleName, memberName), tx: tx, cancellationToken: cancellationToken)
            .ConfigureAwait(false);
        return true;
    }

    /// <inheritdoc/>
    public virtual async Task<bool> RemoveRoleMemberIfExistsAsync(
        IDbConnection db,
        string roleName,
        string memberName,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        if (!await DoesRoleMemberExistAsync(db, roleName, memberName, tx, cancellationToken).ConfigureAwait(false))
        {
            return false;
        }

        await ExecuteAsync(db, SqlRemoveRoleMember(roleName, memberName), tx: tx, cancellationToken: cancellationToken)
            .ConfigureAwait(false);

        // From version 16, that takes away only what one role granted, and gives a warning when others granted it too
        var (sql, parameters) = SqlGetRoleMemberGrantors(roleName, memberName);
        var grantors = await QueryAsync<string>(db, sql, parameters, tx: tx, cancellationToken: cancellationToken)
            .ConfigureAwait(false);
        await ExecuteTogetherAsync(
                db,
                [.. grantors.Select(g => SqlRemoveRoleMember(roleName, memberName, g))],
                tx,
                cancellationToken
            )
            .ConfigureAwait(false);
        return true;
    }
}

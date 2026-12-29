using System.Data;
using MJCZone.DapperMatic.Models;

namespace MJCZone.DapperMatic.Providers.MySql;

public partial class MySqlMethods
{
    /// <inheritdoc/>
    public virtual async Task<bool> DoesRoleExistAsync(
        IDbConnection db,
        string roleName,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    ) => await GetRoleAsync(db, roleName, tx, cancellationToken).ConfigureAwait(false) is not null;

    /// <inheritdoc/>
    public virtual async Task<DmMySqlRole?> GetRoleAsync(
        IDbConnection db,
        string roleName,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(roleName);
        var roles = await GetRolesAsync(db, null, tx, cancellationToken).ConfigureAwait(false);
        return roles.Find(x => x.Name == roleName);
    }

    /// <inheritdoc/>
    public virtual async Task<List<DmMySqlRole>> GetRolesAsync(
        IDbConnection db,
        string? roleNameFilter = null,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        var server = await GetServerAsync(db, tx, cancellationToken).ConfigureAwait(false);
        if (!server.HasRoles)
        {
            return [];
        }

        var (sql, parameters) = SqlGetRoles(server.IsMariaDb, roleNameFilter);
        var names = await QueryAsync<string>(
                db,
                sql,
                parameters,
                tx: tx,
                cancellationToken: cancellationToken
            )
            .ConfigureAwait(false);
        return [.. names.Select(n => new DmMySqlRole(n))];
    }

    /// <inheritdoc/>
    public virtual async Task<List<string>> GetRoleNamesAsync(
        IDbConnection db,
        string? roleNameFilter = null,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    ) => [.. (await GetRolesAsync(db, roleNameFilter, tx, cancellationToken).ConfigureAwait(false)).Select(x => x.Name)];

    /// <inheritdoc/>
    public virtual async Task<bool> CreateRoleIfNotExistsAsync(
        IDbConnection db,
        DmMySqlRole role,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        ArgumentNullException.ThrowIfNull(role);
        if (!(await GetServerAsync(db, tx, cancellationToken).ConfigureAwait(false)).HasRoles)
        {
            throw new NotSupportedException("This server does not have roles. MySQL has them from version 8.0.");
        }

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
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    ) => CreateRoleIfNotExistsAsync(db, new DmMySqlRole(roleName), tx, cancellationToken);

    /// <inheritdoc/>
    public virtual async Task<bool> RenameRoleIfExistsAsync(
        IDbConnection db,
        string roleName,
        string newRoleName,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        var renamed = new DmMySqlRole(newRoleName);
        if (!await DoesRoleExistAsync(db, roleName, tx, cancellationToken).ConfigureAwait(false))
        {
            return false;
        }

        if ((await GetServerAsync(db, tx, cancellationToken).ConfigureAwait(false)).IsMariaDb)
        {
            throw new NotSupportedException("MariaDB cannot rename a role. Create the new one, and give it the permissions and members.");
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
        return members.Exists(m => IsRole(m, memberName));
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
        var server = await GetServerAsync(db, tx, cancellationToken).ConfigureAwait(false);
        if (!server.HasRoles)
        {
            return [];
        }

        var (sql, parameters) = SqlGetRoleMembers(server.IsMariaDb, roleName);
        var members = await QueryAsync<string>(db, sql, parameters, tx: tx, cancellationToken: cancellationToken)
            .ConfigureAwait(false);
        return [.. members.Select(DmMySqlUser.WithoutAnyHost)];
    }

    /// <inheritdoc/>
    public virtual async Task<bool> AddRoleMemberIfNotExistsAsync(
        IDbConnection db,
        string roleName,
        string memberName,
        bool isDefault = true,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        if (await DoesRoleMemberExistAsync(db, roleName, memberName, tx, cancellationToken).ConfigureAwait(false))
        {
            return false;
        }

        var server = await GetServerAsync(db, tx, cancellationToken).ConfigureAwait(false);
        if (!server.HasRoles)
        {
            throw new NotSupportedException("This server does not have roles. MySQL has them from version 8.0.");
        }

        // A user has the permissions of a role only while the role is active, and a default role is active from the start
        List<string> defaults = [];
        isDefault = isDefault && !await DoesRoleExistAsync(db, memberName, tx, cancellationToken).ConfigureAwait(false);
        if (isDefault)
        {
            var (sql, parameters) = SqlGetDefaultRoles(server.IsMariaDb, memberName);
            defaults = await QueryAsync<string>(db, sql, parameters, tx: tx, cancellationToken: cancellationToken)
                .ConfigureAwait(false);
            if (server.IsMariaDb && defaults.Count > 0)
            {
                throw new InvalidOperationException(
                    $"'{memberName}' has the default role '{defaults[0]}', and MariaDB allows only one. Make '{defaults[0]}' a member of "
                        + $"'{roleName}', or pass isDefault: false."
                );
            }
        }

        await ExecuteAsync(db, SqlAddRoleMember(roleName, memberName), tx: tx, cancellationToken: cancellationToken)
            .ConfigureAwait(false);
        if (isDefault)
        {
            await ExecuteAsync(
                    db,
                    SqlSetDefaultRoles(server.IsMariaDb, memberName, [.. defaults, server.IsMariaDb ? roleName : $"{roleName}@%"]),
                    tx: tx,
                    cancellationToken: cancellationToken
                )
                .ConfigureAwait(false);
        }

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

        if ((await GetServerAsync(db, tx, cancellationToken).ConfigureAwait(false)).IsMariaDb)
        {
            // MariaDB would keep it as the default role
            var (sql, parameters) = SqlGetDefaultRoles(isMariaDb: true, memberName);
            var defaults = await QueryAsync<string>(db, sql, parameters, tx: tx, cancellationToken: cancellationToken)
                .ConfigureAwait(false);
            if (defaults.Contains(roleName))
            {
                await ExecuteAsync(
                        db,
                        SqlSetDefaultRoles(isMariaDb: true, memberName, []),
                        tx: tx,
                        cancellationToken: cancellationToken
                    )
                    .ConfigureAwait(false);
            }
        }

        await ExecuteAsync(db, SqlRemoveRoleMember(roleName, memberName), tx: tx, cancellationToken: cancellationToken)
            .ConfigureAwait(false);
        return true;
    }

    /// <summary>
    /// Finds out which server this is. MySQL 5.7 does not have roles.
    /// </summary>
    private async Task<(bool IsMariaDb, bool HasRoles, Version Version)> GetServerAsync(
        IDbConnection db,
        IDbTransaction? tx,
        CancellationToken cancellationToken
    )
    {
        var versionText =
            await ExecuteScalarAsync<string>(db, "SELECT VERSION()", tx: tx, cancellationToken: cancellationToken)
                .ConfigureAwait(false) ?? string.Empty;
        var version = DbProviderUtils.ExtractVersionFromVersionString(versionText);
        var isMariaDb = versionText.Contains("MariaDB", StringComparison.OrdinalIgnoreCase);
        return (isMariaDb, isMariaDb || version >= new Version(8, 0), version);
    }
}

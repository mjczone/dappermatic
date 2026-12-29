using System.Data;
using MJCZone.DapperMatic.Models;

namespace MJCZone.DapperMatic.Providers.SqlServer;

public partial class SqlServerMethods
{
    /// <inheritdoc/>
    public virtual async Task<bool> DoesUserExistAsync(
        IDbConnection db,
        string userName,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    ) => await GetUserAsync(db, userName, tx, cancellationToken).ConfigureAwait(false) is not null;

    /// <inheritdoc/>
    public virtual async Task<DmSqlServerUser?> GetUserAsync(
        IDbConnection db,
        string userName,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(userName);
        var users = await GetUsersAsync(db, null, tx, cancellationToken).ConfigureAwait(false);
        return users.Find(x => x.Name == userName) ?? users.Find(x => x.Name.Equals(userName, StringComparison.OrdinalIgnoreCase));
    }

    /// <inheritdoc/>
    public virtual async Task<List<DmSqlServerUser>> GetUsersAsync(
        IDbConnection db,
        string? userNameFilter = null,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        var (sql, parameters) = SqlGetUsers(userNameFilter);
        var rows = await QueryAsync<(string Name, string? LoginName, string? DefaultSchema)>(
                db,
                sql,
                parameters,
                tx: tx,
                cancellationToken: cancellationToken
            )
            .ConfigureAwait(false);
        return [.. rows.Select(r => new DmSqlServerUser(r.Name, r.LoginName, r.DefaultSchema))];
    }

    /// <inheritdoc/>
    public virtual async Task<List<string>> GetUserNamesAsync(
        IDbConnection db,
        string? userNameFilter = null,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    ) => [.. (await GetUsersAsync(db, userNameFilter, tx, cancellationToken).ConfigureAwait(false)).Select(x => x.Name)];

    /// <inheritdoc/>
    public virtual async Task<bool> CreateUserIfNotExistsAsync(
        IDbConnection db,
        DmSqlServerUser user,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        ArgumentNullException.ThrowIfNull(user);
        if (await DoesUserExistAsync(db, user.Name, tx, cancellationToken).ConfigureAwait(false))
        {
            return false;
        }

        await ExecuteAsync(db, SqlCreateUser(user), tx: tx, cancellationToken: cancellationToken).ConfigureAwait(false);
        return true;
    }

    /// <inheritdoc/>
    public virtual Task<bool> CreateUserIfNotExistsAsync(
        IDbConnection db,
        string userName,
        string? loginName = null,
        string? defaultSchema = null,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    ) => CreateUserIfNotExistsAsync(db, new DmSqlServerUser(userName, loginName, defaultSchema), tx, cancellationToken);

    /// <inheritdoc/>
    public virtual async Task<bool> AlterUserIfExistsAsync(
        IDbConnection db,
        DmSqlServerUser user,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        ArgumentNullException.ThrowIfNull(user);
        if (!await DoesUserExistAsync(db, user.Name, tx, cancellationToken).ConfigureAwait(false))
        {
            return false;
        }

        if ((user.LoginName ?? user.DefaultSchema) is not null)
        {
            await ExecuteAsync(db, SqlAlterUser(user), tx: tx, cancellationToken: cancellationToken).ConfigureAwait(false);
        }

        return true;
    }

    /// <inheritdoc/>
    public virtual async Task<bool> RenameUserIfExistsAsync(
        IDbConnection db,
        string userName,
        string newUserName,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        var renamed = new DmSqlServerUser(newUserName);
        if (!await DoesUserExistAsync(db, userName, tx, cancellationToken).ConfigureAwait(false))
        {
            return false;
        }

        await ExecuteAsync(db, SqlRenameUser(userName, renamed.Name), tx: tx, cancellationToken: cancellationToken)
            .ConfigureAwait(false);
        return true;
    }

    /// <inheritdoc/>
    public virtual async Task<bool> DropUserIfExistsAsync(
        IDbConnection db,
        string userName,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        if (!await DoesUserExistAsync(db, userName, tx, cancellationToken).ConfigureAwait(false))
        {
            return false;
        }

        await ExecuteAsync(db, SqlDropUser(userName), tx: tx, cancellationToken: cancellationToken).ConfigureAwait(false);
        return true;
    }
}

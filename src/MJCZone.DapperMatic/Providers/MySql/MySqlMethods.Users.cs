using System.Data;
using MJCZone.DapperMatic.Models;

namespace MJCZone.DapperMatic.Providers.MySql;

public partial class MySqlMethods
{
    /// <inheritdoc/>
    public virtual async Task<bool> DoesUserExistAsync(
        IDbConnection db,
        string userName,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    ) => await GetUserAsync(db, userName, tx, cancellationToken).ConfigureAwait(false) is not null;

    /// <inheritdoc/>
    public virtual async Task<DmMySqlUser?> GetUserAsync(
        IDbConnection db,
        string userName,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(userName);
        var users = await GetUsersAsync(db, null, tx, cancellationToken).ConfigureAwait(false);
        return users.Find(x => IsRole(x.Name, userName));
    }

    /// <inheritdoc/>
    public virtual async Task<List<DmMySqlUser>> GetUsersAsync(
        IDbConnection db,
        string? userNameFilter = null,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        var server = await GetServerAsync(db, tx, cancellationToken).ConfigureAwait(false);
        var (sql, parameters) = SqlGetUsers(server.IsMariaDb, userNameFilter);
        var rows = await QueryAsync<(string Name, int IsLocked)>(
                db,
                sql,
                parameters,
                tx: tx,
                cancellationToken: cancellationToken
            )
            .ConfigureAwait(false);
        return [.. rows.Select(r => new DmMySqlUser(r.Name, null, r.IsLocked == 1))];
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
        DmMySqlUser user,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        ArgumentNullException.ThrowIfNull(user);
        if (await DoesUserExistAsync(db, user.Name, tx, cancellationToken).ConfigureAwait(false))
        {
            return false;
        }

        if (user.Password is null)
        {
            throw new ArgumentException("A new user needs a password.", nameof(user));
        }

        var server = await GetServerAsync(db, tx, cancellationToken).ConfigureAwait(false);
        var (sql, parameters) = SqlCreateUser(server.IsMariaDb, user);
        await ExecuteAsync(db, sql, parameters, tx: tx, cancellationToken: cancellationToken).ConfigureAwait(false);
        return true;
    }

    /// <inheritdoc/>
    public virtual Task<bool> CreateUserIfNotExistsAsync(
        IDbConnection db,
        string userName,
        string password,
        bool isLocked = false,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    ) => CreateUserIfNotExistsAsync(db, new DmMySqlUser(userName, password, isLocked), tx, cancellationToken);

    /// <inheritdoc/>
    public virtual async Task<bool> AlterUserIfExistsAsync(
        IDbConnection db,
        DmMySqlUser user,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        ArgumentNullException.ThrowIfNull(user);
        if (!await DoesUserExistAsync(db, user.Name, tx, cancellationToken).ConfigureAwait(false))
        {
            return false;
        }

        var server = await GetServerAsync(db, tx, cancellationToken).ConfigureAwait(false);
        var (sql, parameters) = SqlAlterUser(server.IsMariaDb, user);
        await ExecuteAsync(db, sql, parameters, tx: tx, cancellationToken: cancellationToken).ConfigureAwait(false);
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
        var renamed = new DmMySqlUser(newUserName);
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

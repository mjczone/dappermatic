using System.Data;
using MJCZone.DapperMatic.Models;

namespace MJCZone.DapperMatic.Providers.SqlServer;

public partial class SqlServerMethods
{
    /// <inheritdoc/>
    public virtual async Task<bool> DoesLoginExistAsync(
        IDbConnection db,
        string loginName,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    ) => await GetLoginAsync(db, loginName, tx, cancellationToken).ConfigureAwait(false) is not null;

    /// <inheritdoc/>
    public virtual async Task<DmSqlServerLogin?> GetLoginAsync(
        IDbConnection db,
        string loginName,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(loginName);
        var logins = await GetLoginsAsync(db, null, tx, cancellationToken).ConfigureAwait(false);
        return logins.Find(x => x.Name == loginName) ?? logins.Find(x => x.Name.Equals(loginName, StringComparison.OrdinalIgnoreCase));
    }

    /// <inheritdoc/>
    public virtual async Task<List<DmSqlServerLogin>> GetLoginsAsync(
        IDbConnection db,
        string? loginNameFilter = null,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        var (sql, parameters) = SqlGetLogins(loginNameFilter);
        var rows = await QueryAsync<(string Name, string? DefaultDatabase, bool IsEnabled, bool ChecksPasswordPolicy)>(
                db,
                sql,
                parameters,
                tx: tx,
                cancellationToken: cancellationToken
            )
            .ConfigureAwait(false);
        return [.. rows.Select(r => new DmSqlServerLogin(r.Name, null, r.DefaultDatabase, r.IsEnabled, r.ChecksPasswordPolicy))];
    }

    /// <inheritdoc/>
    public virtual async Task<List<string>> GetLoginNamesAsync(
        IDbConnection db,
        string? loginNameFilter = null,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    ) => [.. (await GetLoginsAsync(db, loginNameFilter, tx, cancellationToken).ConfigureAwait(false)).Select(x => x.Name)];

    /// <inheritdoc/>
    public virtual async Task<bool> CreateLoginIfNotExistsAsync(
        IDbConnection db,
        DmSqlServerLogin login,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        ArgumentNullException.ThrowIfNull(login);
        if (await DoesLoginExistAsync(db, login.Name, tx, cancellationToken).ConfigureAwait(false))
        {
            return false;
        }

        if (login.Password is null)
        {
            throw new ArgumentException("A new login needs a password.", nameof(login));
        }

        List<string> statements = [SqlCreateLogin(login)];
        if (!login.IsEnabled)
        {
            statements.Add(SqlSetLoginEnabled(login.Name, isEnabled: false));
        }

        await ExecuteTogetherAsync(db, statements, tx, cancellationToken).ConfigureAwait(false);
        return true;
    }

    /// <inheritdoc/>
    public virtual Task<bool> CreateLoginIfNotExistsAsync(
        IDbConnection db,
        string loginName,
        string password,
        string? defaultDatabase = null,
        bool isEnabled = true,
        bool checksPasswordPolicy = true,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    ) => CreateLoginIfNotExistsAsync(db, new DmSqlServerLogin(loginName, password, defaultDatabase, isEnabled, checksPasswordPolicy), tx, cancellationToken);

    /// <inheritdoc/>
    public virtual async Task<bool> AlterLoginIfExistsAsync(
        IDbConnection db,
        DmSqlServerLogin login,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        ArgumentNullException.ThrowIfNull(login);
        if (!await DoesLoginExistAsync(db, login.Name, tx, cancellationToken).ConfigureAwait(false))
        {
            return false;
        }

        await ExecuteTogetherAsync(
                db,
                [SqlAlterLogin(login), SqlSetLoginEnabled(login.Name, login.IsEnabled)],
                tx,
                cancellationToken
            )
            .ConfigureAwait(false);
        return true;
    }

    /// <inheritdoc/>
    public virtual async Task<bool> RenameLoginIfExistsAsync(
        IDbConnection db,
        string loginName,
        string newLoginName,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        var renamed = new DmSqlServerLogin(newLoginName);
        if (!await DoesLoginExistAsync(db, loginName, tx, cancellationToken).ConfigureAwait(false))
        {
            return false;
        }

        await ExecuteAsync(db, SqlRenameLogin(loginName, renamed.Name), tx: tx, cancellationToken: cancellationToken)
            .ConfigureAwait(false);
        return true;
    }

    /// <inheritdoc/>
    public virtual async Task<bool> DropLoginIfExistsAsync(
        IDbConnection db,
        string loginName,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        if (!await DoesLoginExistAsync(db, loginName, tx, cancellationToken).ConfigureAwait(false))
        {
            return false;
        }

        await ExecuteAsync(db, SqlDropLogin(loginName), tx: tx, cancellationToken: cancellationToken).ConfigureAwait(false);
        return true;
    }
}

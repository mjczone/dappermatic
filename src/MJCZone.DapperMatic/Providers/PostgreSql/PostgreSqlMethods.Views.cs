using System.Data;

namespace MJCZone.DapperMatic.Providers.PostgreSql;

public partial class PostgreSqlMethods
{
    /// <inheritdoc/>
    public virtual async Task<bool> CreateSecurityInvokerViewIfNotExistsAsync(
        IDbConnection db,
        string? schemaName,
        string viewName,
        string definition,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(definition);
        RequireSupportedName("schema", schemaName);
        RequireSupportedName("view", viewName);

        if (await DoesViewExistAsync(db, schemaName, viewName, tx, cancellationToken).ConfigureAwait(false))
        {
            return false;
        }

        await RequireSecurityInvokerAsync(db, tx, cancellationToken).ConfigureAwait(false);
        await ExecuteAsync(
                db,
                SqlCreateSecurityInvokerView(schemaName, viewName, definition),
                tx: tx,
                cancellationToken: cancellationToken
            )
            .ConfigureAwait(false);
        return true;
    }

    /// <inheritdoc/>
    public virtual async Task<bool> IsSecurityInvokerViewAsync(
        IDbConnection db,
        string? schemaName,
        string viewName,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(viewName);
        var (sql, parameters) = SqlIsSecurityInvokerView(schemaName, viewName);
        return await ExecuteScalarAsync<int>(db, sql, parameters, tx: tx, cancellationToken: cancellationToken)
                .ConfigureAwait(false) > 0;
    }

    /// <inheritdoc/>
    public virtual async Task<bool> SetSecurityInvokerIfViewExistsAsync(
        IDbConnection db,
        string? schemaName,
        string viewName,
        bool isSecurityInvoker,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        if (!await DoesViewExistAsync(db, schemaName, viewName, tx, cancellationToken).ConfigureAwait(false))
        {
            return false;
        }

        await RequireSecurityInvokerAsync(db, tx, cancellationToken).ConfigureAwait(false);
        await ExecuteAsync(
                db,
                SqlSetSecurityInvoker(schemaName, viewName, isSecurityInvoker),
                tx: tx,
                cancellationToken: cancellationToken
            )
            .ConfigureAwait(false);
        return true;
    }

    /// <inheritdoc/>
    /// <remarks>
    /// The view keeps its options and permissions. Without its options, a security-invoker view would show the rows that
    /// policies hide.
    /// </remarks>
    public override async Task<bool> UpdateViewIfExistsAsync(
        IDbConnection db,
        string? schemaName,
        string viewName,
        string definition,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(definition);
        if (!await DoesViewExistAsync(db, schemaName, viewName, tx, cancellationToken).ConfigureAwait(false))
        {
            return false;
        }

        var (optionsSql, optionsParameters) = SqlGetViewOptions(schemaName, viewName);
        var options = await QueryAsync<(string name, string value)>(
                db,
                optionsSql,
                optionsParameters,
                tx: tx,
                cancellationToken: cancellationToken
            )
            .ConfigureAwait(false);
        var (permissionsSql, permissionsParameters) = SqlGetViewPermissions(schemaName, viewName);
        var permissions = await QueryAsync<(string? role_name, string privilege, bool is_grantable)>(
                db,
                permissionsSql,
                permissionsParameters,
                tx: tx,
                cancellationToken: cancellationToken
            )
            .ConfigureAwait(false);

        await ExecuteTogetherAsync(
                db,
                [
                    SqlDropView(schemaName, viewName),
                    SqlCreateView(schemaName, viewName, definition),
                    .. options.Select(o => SqlSetViewOption(schemaName, viewName, o.name, o.value)),
                    .. permissions.Select(p =>
                        SqlGrantOnView(schemaName, viewName, p.role_name, p.privilege, p.is_grantable)
                    ),
                ],
                tx,
                cancellationToken
            )
            .ConfigureAwait(false);
        return true;
    }

    /// <inheritdoc/>
    public override async Task<bool> RenameViewIfExistsAsync(
        IDbConnection db,
        string? schemaName,
        string viewName,
        string newViewName,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(newViewName);
        RequireSupportedName("view", newViewName);

        if (!await DoesViewExistAsync(db, schemaName, viewName, tx, cancellationToken).ConfigureAwait(false))
        {
            return false;
        }

        await ExecuteAsync(
                db,
                SqlRenameView(schemaName, viewName, newViewName),
                tx: tx,
                cancellationToken: cancellationToken
            )
            .ConfigureAwait(false);
        return true;
    }

    private async Task RequireSecurityInvokerAsync(IDbConnection db, IDbTransaction? tx, CancellationToken cancellationToken)
    {
        var version = await GetDatabaseVersionAsync(db, tx, cancellationToken).ConfigureAwait(false);
        if (version.Major < 15)
        {
            throw new NotSupportedException(
                $"PostgreSQL {version} has no security-invoker views: they need PostgreSQL 15. An ordinary view uses the "
                    + "permissions of its owner, to whom the policies do not apply."
            );
        }
    }
}

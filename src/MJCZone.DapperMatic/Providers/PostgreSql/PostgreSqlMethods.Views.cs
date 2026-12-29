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
    /// <remarks>A security-invoker view stays one. As an ordinary view, it would show the rows that policies hide.</remarks>
    public override async Task<bool> UpdateViewIfExistsAsync(
        IDbConnection db,
        string? schemaName,
        string viewName,
        string definition,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        if (!await IsSecurityInvokerViewAsync(db, schemaName, viewName, tx, cancellationToken).ConfigureAwait(false))
        {
            return await base.UpdateViewIfExistsAsync(db, schemaName, viewName, definition, tx, cancellationToken)
                .ConfigureAwait(false);
        }

        await ExecuteTogetherAsync(
                db,
                [SqlDropView(schemaName, viewName), SqlCreateSecurityInvokerView(schemaName, viewName, definition)],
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

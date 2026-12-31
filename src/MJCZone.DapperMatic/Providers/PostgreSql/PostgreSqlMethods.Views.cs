using System.Data;
using MJCZone.DapperMatic.Providers.Base;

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
        if (await GetViewAsync(db, schemaName, viewName, tx, cancellationToken).ConfigureAwait(false) is not { } stored)
        {
            return false;
        }

        RequireWritableName("View", stored.SchemaName, stored.ViewName);
        var (optionsSql, optionsParameters) = SqlGetViewOptions(schemaName, viewName);
        var options = await QueryAsync<(string name, string value)>(
                db,
                optionsSql,
                optionsParameters,
                tx: tx,
                cancellationToken: cancellationToken
            )
            .ConfigureAwait(false);

        // Replacing it leaves the views that use it alone, but PostgreSQL then accepts only new columns at the end
        var refusal = await TryChangeAsync(
                db,
                () =>
                    ExecuteTogetherAsync(
                        db,
                        [
                            SqlReplaceView(schemaName, viewName, definition),
                            .. options.Select(o => SqlSetViewOption(schemaName, viewName, o.name, o.value)),
                        ],
                        tx,
                        cancellationToken
                    ),
                tx,
                cancellationToken
            )
            .ConfigureAwait(false);
        if (refusal is null)
        {
            return true;
        }

        var dropped = await ReadReleasedViewAsync(db, schemaName, viewName, tx, cancellationToken).ConfigureAwait(false);
        return await InTransactionAsync(
                db,
                tx,
                async transaction =>
                {
                    await ExecuteAsync(db, SqlDropView(schemaName, viewName), tx: transaction, cancellationToken: cancellationToken)
                        .ConfigureAwait(false);
                    await ExecuteAsync(
                            db,
                            SqlCreateView(schemaName, viewName, definition),
                            tx: transaction,
                            cancellationToken: cancellationToken
                        )
                        .ConfigureAwait(false);
                    await RestoreViewAsync(db, dropped, transaction, cancellationToken).ConfigureAwait(false);
                    return true;
                },
                cancellationToken: cancellationToken
            )
            .ConfigureAwait(false);
    }

    /// <summary>
    /// Refuses to change something whose stored name DapperMatic cannot write. A second one would be created beside it.
    /// </summary>
    private void RequireWritableName(string kind, string? storedSchemaName, string storedName)
    {
        foreach (var name in new[] { storedSchemaName, storedName }.OfType<string>().Where(n => n != NormalizeName(n)))
        {
            throw new ChangeRefusedException(
                $"{kind} '{storedSchemaName}.{storedName}' cannot be changed, because DapperMatic would write '{name}' as '{NormalizeName(name)}'."
            );
        }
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

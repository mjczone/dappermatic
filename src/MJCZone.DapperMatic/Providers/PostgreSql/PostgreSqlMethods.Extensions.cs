using System.Data;
using MJCZone.DapperMatic.Models;

namespace MJCZone.DapperMatic.Providers.PostgreSql;

public partial class PostgreSqlMethods
{
    /// <inheritdoc/>
    public virtual async Task<bool> DoesExtensionExistAsync(
        IDbConnection db,
        string extensionName,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    ) => await GetExtensionAsync(db, extensionName, tx, cancellationToken).ConfigureAwait(false) is not null;

    /// <inheritdoc/>
    public virtual async Task<List<string>> GetExtensionNamesAsync(
        IDbConnection db,
        string? extensionNameFilter = null,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    ) =>
        [
            .. (
                await GetExtensionsAsync(db, extensionNameFilter, tx, cancellationToken).ConfigureAwait(false)
            ).Select(e => e.Name),
        ];

    /// <inheritdoc/>
    public virtual async Task<DmPostgreSqlExtension?> GetExtensionAsync(
        IDbConnection db,
        string extensionName,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(extensionName);
        var stored = await GetExtensionsAsync(db, null, tx, cancellationToken).ConfigureAwait(false);
        return stored.Find(e => e.Name.Equals(extensionName.Trim(), StringComparison.OrdinalIgnoreCase));
    }

    /// <inheritdoc/>
    public virtual async Task<List<DmPostgreSqlExtension>> GetExtensionsAsync(
        IDbConnection db,
        string? extensionNameFilter = null,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        var (sql, parameters) = SqlGetExtensions(extensionNameFilter);
        var rows = await QueryAsync<(string extension_name, string schema_name, string version)>(
                db,
                sql,
                parameters,
                tx: tx,
                cancellationToken: cancellationToken
            )
            .ConfigureAwait(false);
        return [.. rows.Select(r => new DmPostgreSqlExtension(r.extension_name, r.schema_name, r.version))];
    }

    /// <inheritdoc/>
    public virtual Task<bool> CreateExtensionIfNotExistsAsync(
        IDbConnection db,
        DmPostgreSqlExtension extension,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        ArgumentNullException.ThrowIfNull(extension);
        return CreateTypeIfNotExistsAsync(
            db,
            own => DoesExtensionExistAsync(db, extension.Name, own, cancellationToken),
            async own => [await GetCreateStatementAsync(db, extension, own, cancellationToken).ConfigureAwait(false)],
            tx,
            cancellationToken
        );
    }

    /// <inheritdoc/>
    public virtual Task<bool> CreateExtensionIfNotExistsAsync(
        IDbConnection db,
        string extensionName,
        string? schemaName = null,
        string? version = null,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    ) =>
        CreateExtensionIfNotExistsAsync(
            db,
            new DmPostgreSqlExtension(extensionName, schemaName, version),
            tx,
            cancellationToken
        );

    /// <inheritdoc/>
    public virtual async Task<bool> AlterExtensionIfExistsAsync(
        IDbConnection db,
        DmPostgreSqlExtension extension,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        ArgumentNullException.ThrowIfNull(extension);
        if (
            await GetExtensionAsync(db, extension.Name, tx, cancellationToken).ConfigureAwait(false) is not { } stored
        )
        {
            return false;
        }

        List<string> statements = [];
        if (extension.SchemaName is { } schemaName && !IsNameOf(stored.SchemaName!, schemaName))
        {
            statements.Add(SqlMoveExtension(stored.Name, schemaName));
        }

        if (extension.Version is { } version && version != stored.Version)
        {
            statements.Add(SqlUpdateExtension(stored.Name, version));
        }

        if (statements.Count > 0)
        {
            await ExecuteTogetherAsync(db, statements, tx, cancellationToken).ConfigureAwait(false);
            await ReloadTypesAsync(db, cancellationToken).ConfigureAwait(false);
        }

        return true;
    }

    /// <inheritdoc/>
    public virtual async Task<bool> DropExtensionIfExistsAsync(
        IDbConnection db,
        string extensionName,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        if (await GetExtensionAsync(db, extensionName, tx, cancellationToken).ConfigureAwait(false) is not { } stored)
        {
            return false;
        }

        await ExecuteAsync(db, SqlDropExtension(stored.Name), tx: tx, cancellationToken: cancellationToken)
            .ConfigureAwait(false);
        return true;
    }

    private async Task<string> GetCreateStatementAsync(
        IDbConnection db,
        DmPostgreSqlExtension extension,
        IDbTransaction? tx,
        CancellationToken cancellationToken
    )
    {
        var (sql, parameters) = SqlGetDemandedExtensionSchema(extension);
        var demanded = await ExecuteScalarAsync<string>(
                db,
                sql,
                parameters,
                tx: tx,
                cancellationToken: cancellationToken
            )
            .ConfigureAwait(false);
        return SqlCreateExtension(extension, hasSchema: string.IsNullOrEmpty(demanded));
    }

    /// <summary>
    /// Compares a declared extension with the database, and adds what follows to the plan.
    /// </summary>
    private async Task PlanExtensionAsync(
        IDbConnection db,
        DmPostgreSqlExtension declared,
        TypePlan plan,
        IDbTransaction? tx,
        CancellationToken cancellationToken
    )
    {
        var stored = await GetExtensionAsync(db, declared.Name, tx, cancellationToken).ConfigureAwait(false);
        if (stored is null)
        {
            plan.Add(declared, DmProviderElementChangeType.Created);
            plan.Statements.Add(await GetCreateStatementAsync(db, declared, tx, cancellationToken).ConfigureAwait(false));
            return;
        }

        if (declared.SchemaName is { } schemaName && !IsNameOf(stored.SchemaName!, schemaName))
        {
            plan.AddDrift(
                declared.Name,
                schemaName,
                stored.SchemaName!,
                $"The extension '{declared.Name}' is in schema '{stored.SchemaName}'. Other tables can use it there."
            );
        }

        if (declared.Version is not { } version || version == stored.Version)
        {
            return;
        }

        if (plan.ApplyChanges)
        {
            plan.Add(declared, DmProviderElementChangeType.Changed, $"version {stored.Version} to {version}");
            plan.Statements.Add(SqlUpdateExtension(stored.Name, version));
        }
        else
        {
            plan.AddDrift(
                declared.Name,
                version,
                stored.Version!,
                $"The extension '{declared.Name}' has version {stored.Version}."
            );
        }
    }
}

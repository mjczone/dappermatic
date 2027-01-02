using System.Data;
using MJCZone.DapperMatic.Models;
using MJCZone.DapperMatic.Providers.Base;

namespace MJCZone.DapperMatic.Providers.PostgreSql;

public partial class PostgreSqlMethods
{
    /// <inheritdoc/>
    public virtual async Task<bool> DoesMaterializedViewExistAsync(
        IDbConnection db,
        string? schemaName,
        string viewName,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(viewName);
        return (
            await GetMaterializedViewNamesAsync(db, schemaName, null, tx, cancellationToken).ConfigureAwait(false)
        ).Contains(NormalizeName(viewName), StringComparer.OrdinalIgnoreCase);
    }

    /// <inheritdoc/>
    public virtual async Task<bool> CreateMaterializedViewIfNotExistsAsync(
        IDbConnection db,
        DmPostgreSqlMaterializedView view,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        ArgumentNullException.ThrowIfNull(view);
        RequireSupportedName("schema", view.SchemaName);
        RequireSupportedName("materialized view", view.ViewName);
        if (await DoesMaterializedViewExistAsync(db, view.SchemaName, view.ViewName, tx, cancellationToken).ConfigureAwait(false))
        {
            return false;
        }

        await InTransactionAsync(
                db,
                tx,
                async transaction =>
                {
                    await CreateMaterializedViewAsync(db, view, transaction, cancellationToken).ConfigureAwait(false);
                    return true;
                },
                cancellationToken: cancellationToken
            )
            .ConfigureAwait(false);
        return true;
    }

    /// <inheritdoc/>
    public virtual async Task<bool> CreateMaterializedViewIfNotExistsAsync(
        IDbConnection db,
        string? schemaName,
        string viewName,
        string definition,
        IEnumerable<DmIndex>? indexes = null,
        bool isPopulated = true,
        IEnumerable<string>? options = null,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        return await CreateMaterializedViewIfNotExistsAsync(
                db,
                new DmPostgreSqlMaterializedView(schemaName, viewName, definition, indexes, isPopulated, options),
                tx,
                cancellationToken
            )
            .ConfigureAwait(false);
    }

    /// <inheritdoc/>
    public virtual async Task<DmPostgreSqlMaterializedView?> GetMaterializedViewAsync(
        IDbConnection db,
        string? schemaName,
        string viewName,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(viewName);
        return (
            await GetMaterializedViewsAsync(db, schemaName, viewName, tx, cancellationToken).ConfigureAwait(false)
        ).Find(v => v.ViewName.Equals(NormalizeName(viewName), StringComparison.OrdinalIgnoreCase));
    }

    /// <inheritdoc/>
    public virtual async Task<List<string>> GetMaterializedViewNamesAsync(
        IDbConnection db,
        string? schemaName,
        string? viewNameFilter = null,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        var (sql, parameters) = SqlGetMaterializedViews(schemaName, viewNameFilter);
        var rows = await QueryAsync<PostgreSqlMaterializedViewRow>(db, sql, parameters, tx: tx, cancellationToken: cancellationToken)
            .ConfigureAwait(false);
        return [.. rows.Select(r => r.ViewName)];
    }

    /// <inheritdoc/>
    public virtual async Task<List<DmPostgreSqlMaterializedView>> GetMaterializedViewsAsync(
        IDbConnection db,
        string? schemaName,
        string? viewNameFilter = null,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        var (sql, parameters) = SqlGetMaterializedViews(schemaName, viewNameFilter);
        var rows = await QueryAsync<PostgreSqlMaterializedViewRow>(db, sql, parameters, tx: tx, cancellationToken: cancellationToken)
            .ConfigureAwait(false);
        var views = new List<DmPostgreSqlMaterializedView>();
        foreach (var row in rows)
        {
            var indexes = await GetIndexesAsync(db, row.SchemaName, row.ViewName, null, tx, cancellationToken).ConfigureAwait(false);
            views.Add(
                new DmPostgreSqlMaterializedView(
                    row.SchemaName,
                    row.ViewName,
                    row.Definition.Trim().TrimEnd(';'),
                    indexes,
                    row.IsPopulated,
                    row.Options?.Split(", ")
                )
                {
                    OtherFeatures = row.OtherFeatures,
                }
            );
        }

        return views;
    }

    /// <inheritdoc/>
    public virtual async Task<bool> UpdateMaterializedViewIfExistsAsync(
        IDbConnection db,
        DmPostgreSqlMaterializedView view,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        ArgumentNullException.ThrowIfNull(view);
        var stored = await GetMaterializedViewAsync(db, view.SchemaName, view.ViewName, tx, cancellationToken).ConfigureAwait(false);
        if (stored is null)
        {
            return false;
        }

        RequireWritableName("Materialized view", stored.SchemaName, stored.ViewName);
        if (await IsSameMaterializedViewAsync(db, stored, view, tx, cancellationToken).ConfigureAwait(false))
        {
            await InTransactionAsync(
                    db,
                    tx,
                    async transaction =>
                    {
                        await ApplyIndexesAsync(db, stored, view, transaction, cancellationToken).ConfigureAwait(false);
                        return true;
                    },
                    cancellationToken: cancellationToken
                )
                .ConfigureAwait(false);
            return true;
        }

        if (DescribeLoss(stored) is { } features)
        {
            throw new ChangeRefusedException(
                $"Materialized view '{stored.ViewName}' cannot be created again, because that would lose {features}."
            );
        }

        var dropped = await ReadReleasedViewAsync(db, view.SchemaName, view.ViewName, tx, cancellationToken).ConfigureAwait(false);
        await InTransactionAsync(
                db,
                tx,
                async transaction =>
                {
                    await ExecuteAsync(
                            db,
                            SqlDropMaterializedView(view.SchemaName, view.ViewName),
                            tx: transaction,
                            cancellationToken: cancellationToken
                        )
                        .ConfigureAwait(false);
                    await CreateMaterializedViewAsync(db, view, transaction, cancellationToken).ConfigureAwait(false);
                    await RestoreViewAsync(db, dropped, transaction, cancellationToken).ConfigureAwait(false);
                    return true;
                },
                cancellationToken: cancellationToken
            )
            .ConfigureAwait(false);
        return true;
    }

    /// <inheritdoc/>
    public virtual async Task<bool> UpdateMaterializedViewIfExistsAsync(
        IDbConnection db,
        string? schemaName,
        string viewName,
        string definition,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        var stored = await GetMaterializedViewAsync(db, schemaName, viewName, tx, cancellationToken).ConfigureAwait(false);
        if (stored is null)
        {
            return false;
        }

        stored.Definition = definition;
        return await UpdateMaterializedViewIfExistsAsync(db, stored, tx, cancellationToken).ConfigureAwait(false);
    }

    /// <inheritdoc/>
    public virtual async Task<bool> RefreshMaterializedViewIfExistsAsync(
        IDbConnection db,
        string? schemaName,
        string viewName,
        bool isConcurrent = false,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        if (!await DoesMaterializedViewExistAsync(db, schemaName, viewName, tx, cancellationToken).ConfigureAwait(false))
        {
            return false;
        }

        await ExecuteAsync(
                db,
                SqlRefreshMaterializedView(schemaName, viewName, isConcurrent),
                tx: tx,
                cancellationToken: cancellationToken
            )
            .ConfigureAwait(false);
        return true;
    }

    /// <inheritdoc/>
    public virtual async Task<bool> RenameMaterializedViewIfExistsAsync(
        IDbConnection db,
        string? schemaName,
        string viewName,
        string newViewName,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(newViewName);
        RequireSupportedName("materialized view", newViewName);
        if (!await DoesMaterializedViewExistAsync(db, schemaName, viewName, tx, cancellationToken).ConfigureAwait(false))
        {
            return false;
        }

        await ExecuteAsync(
                db,
                SqlRenameMaterializedView(schemaName, viewName, newViewName),
                tx: tx,
                cancellationToken: cancellationToken
            )
            .ConfigureAwait(false);
        return true;
    }

    /// <inheritdoc/>
    public virtual async Task<bool> DropMaterializedViewIfExistsAsync(
        IDbConnection db,
        string? schemaName,
        string viewName,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        if (!await DoesMaterializedViewExistAsync(db, schemaName, viewName, tx, cancellationToken).ConfigureAwait(false))
        {
            return false;
        }

        await ExecuteAsync(db, SqlDropMaterializedView(schemaName, viewName), tx: tx, cancellationToken: cancellationToken)
            .ConfigureAwait(false);
        return true;
    }

    /// <summary>
    /// Describes what a materialized view would lose when it is dropped and created again, or gives null.
    /// </summary>
    private static string? DescribeLoss(DmPostgreSqlMaterializedView stored) =>
        stored.OtherFeatures
        ?? stored
            .Indexes.Where(i => i.OtherFeatures is not null)
            .Select(i => $"index '{i.IndexName}' with {i.OtherFeatures}")
            .FirstOrDefault();

    /// <summary>
    /// Determines whether a stored materialized view has the query and the options of a declared one. Creating it again runs the whole
    /// query, so that is worth avoiding.
    /// </summary>
    private async Task<bool> IsSameMaterializedViewAsync(
        IDbConnection db,
        DmPostgreSqlMaterializedView stored,
        DmPostgreSqlMaterializedView view,
        IDbTransaction? tx,
        CancellationToken cancellationToken
    )
    {
        // An option without a value is on
        static HashSet<string> Options(DmPostgreSqlMaterializedView v) =>
            [
                .. v
                    .Options.Select(o => o.Replace(" ", string.Empty, StringComparison.Ordinal).ToLowerInvariant())
                    .Select(o => o.Contains('=', StringComparison.Ordinal) ? o : $"{o}=true"),
            ];

        if ((view.IsPopulated && !stored.IsPopulated) || !Options(stored).SetEquals(Options(view)))
        {
            return false;
        }

        var name = $"dm_{Guid.NewGuid():N}";
        string? definition = null;
        var refusal = await TryChangeAsync(
                db,
                async () =>
                {
                    await ExecuteAsync(
                            db,
                            SqlCreateComparedView(name, view.SchemaName, view.Definition),
                            tx: tx,
                            cancellationToken: cancellationToken
                        )
                        .ConfigureAwait(false);
                    definition = await ExecuteScalarAsync<string>(db, SqlGetComparedView(name), tx: tx, cancellationToken: cancellationToken)
                        .ConfigureAwait(false);
                    await ExecuteAsync(db, SqlDropView(TemporarySchema, name), tx: tx, cancellationToken: cancellationToken)
                        .ConfigureAwait(false);
                },
                tx,
                cancellationToken
            )
            .ConfigureAwait(false);
        return refusal is null && definition!.Trim().TrimEnd(';') == stored.Definition;
    }

    /// <summary>
    /// Creates the declared indexes that a materialized view does not have, and replaces those that differ.
    /// </summary>
    private async Task ApplyIndexesAsync(
        IDbConnection db,
        DmPostgreSqlMaterializedView stored,
        DmPostgreSqlMaterializedView view,
        IDbTransaction? tx,
        CancellationToken cancellationToken
    )
    {
        foreach (var index in view.WithName(view.SchemaName, view.ViewName).Indexes)
        {
            var existing = stored.Indexes.Find(i => i.IndexName.Equals(NormalizeName(index.IndexName), StringComparison.OrdinalIgnoreCase));
            if (existing is null)
            {
                await CreateIndexIfNotExistsAsync(db, index, tx, cancellationToken).ConfigureAwait(false);
            }
            else if (await IsSameIndexAsync(db, index, existing, tx, cancellationToken).ConfigureAwait(false) == false)
            {
                _ = existing.OtherFeatures is { } features
                    ? throw new ChangeRefusedException($"Index '{existing.IndexName}' cannot be replaced, because that would lose {features}.")
                    : await AlterIndexIfExistsAsync(db, index, tx, cancellationToken).ConfigureAwait(false);
            }
        }
    }

    private async Task CreateMaterializedViewAsync(
        IDbConnection db,
        DmPostgreSqlMaterializedView view,
        IDbTransaction? tx,
        CancellationToken cancellationToken
    )
    {
        await ExecuteAsync(db, SqlCreateMaterializedView(view), tx: tx, cancellationToken: cancellationToken).ConfigureAwait(false);
        foreach (var index in view.WithName(view.SchemaName, view.ViewName).Indexes)
        {
            await CreateIndexIfNotExistsAsync(db, index, tx, cancellationToken).ConfigureAwait(false);
        }
    }
}

using System.Data;
using MJCZone.DapperMatic.Models;

namespace MJCZone.DapperMatic.Providers.PostgreSql;

public partial class PostgreSqlMethods
{
    /// <inheritdoc/>
    public override bool RefusesChangesUnderViews => true;

    /// <inheritdoc/>
    public override Task<bool> CreateProviderObjectIfNotExistsAsync(
        IDbConnection db,
        DmProviderObject providerObject,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    ) =>
        providerObject is DmPostgreSqlMaterializedView view
            ? CreateMaterializedViewIfNotExistsAsync(db, view, tx, cancellationToken)
            : base.CreateProviderObjectIfNotExistsAsync(db, providerObject, tx, cancellationToken);

    /// <inheritdoc/>
    public override Task<bool> UpdateProviderObjectIfExistsAsync(
        IDbConnection db,
        DmProviderObject providerObject,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    ) =>
        providerObject is DmPostgreSqlMaterializedView view
            ? UpdateMaterializedViewIfExistsAsync(db, view, tx, cancellationToken)
            : base.UpdateProviderObjectIfExistsAsync(db, providerObject, tx, cancellationToken);

    /// <inheritdoc/>
    public override Task<bool> DropProviderObjectIfExistsAsync(
        IDbConnection db,
        string kind,
        string? schemaName,
        string objectName,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    ) => DropMaterializedViewIfExistsAsync(db, schemaName, objectName, tx, cancellationToken);

    /// <inheritdoc/>
    public override async Task<IReadOnlyList<DmReleasedView>> ReleaseViewsAsync(
        IDbConnection db,
        string? schemaName,
        string relationName,
        IReadOnlyCollection<string>? columnNames,
        IReadOnlyCollection<(string? SchemaName, string ViewName)> views,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        ArgumentNullException.ThrowIfNull(views);
        var known = views
            .Select(v => (NormalizeSchemaName(v.SchemaName), NormalizeName(v.ViewName)))
            .ToHashSet();
        var (sql, parameters) = SqlGetDependentViews(schemaName, relationName, columnNames);
        var dependents = await QueryAsync<(string schema_name, string view_name, string kind)>(
                db,
                sql,
                parameters,
                tx: tx,
                cancellationToken: cancellationToken
            )
            .ConfigureAwait(false);
        if (dependents.Any(d => d.kind is not "v" and not "m" || !known.Contains((d.schema_name, d.view_name))))
        {
            return [];
        }

        foreach (var (schema, view, _) in dependents.Where(d => d.kind == "m"))
        {
            var stored = await GetMaterializedViewAsync(db, schema, view, tx, cancellationToken).ConfigureAwait(false);
            if (DescribeLoss(stored!) is not null)
            {
                return [];
            }
        }

        // The views that use other views come first
        var released = new List<DmReleasedView>();
        foreach (var (schema, view, kind) in dependents)
        {
            var dropped = await ReadReleasedViewAsync(db, schema, view, tx, cancellationToken).ConfigureAwait(false);
            var refusal = await TryChangeAsync(
                    db,
                    () =>
                        ExecuteAsync(
                            db,
                            kind == "m" ? SqlDropMaterializedView(schema, view) : SqlDropView(schema, view),
                            tx: tx,
                            cancellationToken: cancellationToken
                        ),
                    tx,
                    cancellationToken
                )
                .ConfigureAwait(false);
            if (refusal is null)
            {
                released.Add(dropped);
            }
        }

        return released;
    }

    /// <inheritdoc/>
    public override async Task RestoreViewAsync(
        IDbConnection db,
        DmReleasedView view,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        ArgumentNullException.ThrowIfNull(view);

        // The model can say that the view is created without rows, but this one had them
        if (
            view.WasPopulated
            && await GetMaterializedViewAsync(db, view.SchemaName, view.ViewName, tx, cancellationToken).ConfigureAwait(false)
                is { IsPopulated: false }
        )
        {
            await ExecuteAsync(
                    db,
                    SqlRefreshMaterializedView(view.SchemaName, view.ViewName, isConcurrent: false),
                    tx: tx,
                    cancellationToken: cancellationToken
                )
                .ConfigureAwait(false);
        }

        var (sql, parameters) = SqlGetViewColumns(view.SchemaName, view.ViewName);
        var columns = await QueryAsync<string>(db, sql, parameters, tx: tx, cancellationToken: cancellationToken).ConfigureAwait(false);
        foreach (var statement in view.RestoreStatements.Where(s => s.Columns.All(columns.Contains)))
        {
            await ExecuteAsync(db, statement.Sql, tx: tx, cancellationToken: cancellationToken).ConfigureAwait(false);
        }
    }

    /// <summary>
    /// Reads what a view that is about to be dropped has besides its query.
    /// </summary>
    private async Task<DmReleasedView> ReadReleasedViewAsync(
        IDbConnection db,
        string? schemaName,
        string viewName,
        IDbTransaction? tx,
        CancellationToken cancellationToken
    )
    {
        var (sql, parameters) = SqlGetViewRestoreStatements(schemaName, viewName);
        var statements = await QueryAsync<(string statement, string? columns)>(
                db,
                sql,
                parameters,
                tx: tx,
                cancellationToken: cancellationToken
            )
            .ConfigureAwait(false);
        var materialized = await GetMaterializedViewAsync(db, schemaName, viewName, tx, cancellationToken).ConfigureAwait(false);
        return new DmReleasedView
        {
            SchemaName = schemaName ?? DefaultSchema,
            ViewName = viewName,
            WasPopulated = materialized is { IsPopulated: true },
            RestoreStatements = [.. statements.Select(s => (s.statement, (IReadOnlyList<string>)(s.columns?.Split('\n') ?? [])))],
        };
    }
}

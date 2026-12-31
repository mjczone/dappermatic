using System.Data;
using MJCZone.DapperMatic.Models;

namespace MJCZone.DapperMatic.Providers.MySql;

public partial class MySqlMethods
{
    /// <inheritdoc/>
    public override async Task<DmProviderElementPlan> GetProviderElementPlanAsync(
        IDbConnection db,
        DmTable table,
        string existingTableName,
        bool applyChanges,
        bool applyDrops,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        ArgumentNullException.ThrowIfNull(table);
        return (
            await PlanElementsAsync(db, table, existingTableName, applyChanges, applyDrops, tx, cancellationToken)
                .ConfigureAwait(false)
        ).Plan;
    }

    /// <inheritdoc/>
    public override async Task ReadProviderElementsAsync(
        IDbConnection db,
        string? schemaName,
        IReadOnlyList<DmTable> tables,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        ArgumentNullException.ThrowIfNull(tables);
        if (tables.Count == 0)
        {
            return;
        }

        var views = await GetStoredFilteredViewsAsync(db, schemaName, null, tx, cancellationToken).ConfigureAwait(false);
        var withGrants = await QueryAsync<string>(
                db,
                SqlGetTablesWithPermissions(),
                tx: tx,
                cancellationToken: cancellationToken
            )
            .ConfigureAwait(false);
        foreach (var table in tables)
        {
            var own = views
                .Where(v => v.View is not null && table.TableName.Equals(v.TableName, StringComparison.OrdinalIgnoreCase))
                .ToList();
            table.ProviderElements.AddRange(own.Select(v => v.View!));

            // Permissions on a filtered view belong to the table too
            foreach (var name in own.Select(v => v.Name).Prepend(table.TableName).Where(withGrants.Contains))
            {
                var grants = await GetGrantsAsync(db, schemaName, name, tx, cancellationToken).ConfigureAwait(false);
                table.ProviderElements.AddRange(
                    name == table.TableName ? grants : grants.Select(g => new DmMySqlGrant(g.Role, g.Privileges, name))
                );
            }
        }

        await ReadTriggersAsync(db, schemaName, tables, tx, cancellationToken).ConfigureAwait(false);
    }

    /// <inheritdoc/>
    /// <remarks>
    /// Neither database can roll these statements back. The order keeps a failure safe: a view is there before the permissions
    /// on it are given.
    /// </remarks>
    public override async Task<DmProviderElementPlan> ApplyProviderElementsAsync(
        IDbConnection db,
        DmTable table,
        bool applyChanges,
        bool applySharedChanges,
        bool applyDrops,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        ArgumentNullException.ThrowIfNull(table);
        var (plan, statements) = await PlanElementsAsync(
                db,
                table,
                table.TableName,
                applyChanges,
                applyDrops,
                tx,
                cancellationToken
            )
            .ConfigureAwait(false);
        async Task<DmProviderElementPlan> ExecuteAllAsync()
        {
            foreach (var sql in statements)
            {
                await ExecuteAsync(db, sql, tx: tx, cancellationToken: cancellationToken).ConfigureAwait(false);
            }

            return plan;
        }

        List<string> changedTriggers =
        [
            .. table
                .ProviderElements.OfType<DmMySqlTrigger>()
                .Where(t => plan.Changes.Any(c => c.Name == t.Name))
                .SelectMany(t => t.PreviousNames.Prepend(t.Name)),
        ];
        if (applyDrops && changedTriggers.Count > 0)
        {
            // When one of the others is refused, a dropped one has to come back too
            changedTriggers.AddRange(table.ProviderElements.OfType<DmDroppedTrigger>().Select(t => t.Name));
        }

        return await (
            table.ProviderElements.Exists(e => e is DmMySqlTrigger) && statements.Count > 0
                ? KeepTriggersAsync(
                    db,
                    table.SchemaName,
                    table.TableName,
                    changedTriggers,
                    ExecuteAllAsync,
                    tx,
                    cancellationToken
                )
                : ExecuteAllAsync()
        ).ConfigureAwait(false);
    }

    /// <summary>
    /// Compares the MySQL elements of a model with the database.
    /// </summary>
    /// <returns>The plan, and the statements that carry it out.</returns>
    private async Task<(DmProviderElementPlan Plan, List<string> Statements)> PlanElementsAsync(
        IDbConnection db,
        DmTable table,
        string existingTableName,
        bool applyChanges,
        bool applyDrops,
        IDbTransaction? tx,
        CancellationToken cancellationToken
    )
    {
        var schema = table.SchemaName;
        var own = table.ProviderElements.Where(e => e.ProviderType == ProviderType).ToList();
        var dropped = own.OfType<DmMySqlDroppedFilteredView>().Select(v => v.Name).ToList();
        CheckElements(table, own, dropped);

        var changes = new List<DmProviderElementChange>();
        var statements = new List<string>();
        var drift = new List<DmSchemaDrift>();
        var stored = await GetStoredFilteredViewsAsync(db, schema, null, tx, cancellationToken).ConfigureAwait(false);

        // A view that was created before the table was renamed has the earlier name of the table
        var tableNames = table
            .PreviousNames.Append(table.TableName)
            .Append(existingTableName)
            .Select(NormalizeName)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        var storedHere = stored.Where(v => v.TableName is not null && tableNames.Contains(v.TableName)).ToList();
        foreach (var view in storedHere.Where(v => dropped.Exists(d => IsNameOf(v.Name, d))).ToList())
        {
            storedHere.Remove(view);
            if (applyDrops)
            {
                changes.Add(ViewChange(view.Name, DmProviderElementChangeType.Dropped));
                statements.Add(SqlDropView(schema, view.Name));
            }
            else
            {
                drift.Add(
                    Drift(
                        view.Name,
                        "absent",
                        Describe(view.View!),
                        $"Filtered view '{view.Name}' is declared as dropped but still exists."
                    )
                );
            }
        }

        var columns = own.Exists(e => e is DmMySqlFilteredView)
            ? await GetViewableColumnsAsync(db, schema, existingTableName, tx, cancellationToken).ConfigureAwait(false)
            : [];
        foreach (var declared in own.OfType<DmMySqlFilteredView>())
        {
            var creation = SqlCreateFilteredView(schema, table.TableName, declared, columns);
            var match = stored.Find(v => v.Name == declared.Name) ?? stored.Find(v => IsNameOf(v.Name, declared.Name));
            if (match?.TableName is { } other && !tableNames.Contains(other))
            {
                // Two models with one view would each take it from the other
                if (await DoesTableExistAsync(db, schema, other, tx, cancellationToken).ConfigureAwait(false))
                {
                    throw new InvalidOperationException(
                        $"The filtered view '{declared.Name}' of table '{table.TableName}' exists already, for table '{other}'."
                    );
                }
            }

            // A declared rename can have it under an earlier name
            match ??= declared.PreviousNames.Select(n => storedHere.Find(v => IsNameOf(v.Name, n))).FirstOrDefault(v => v is not null);
            if (match is null)
            {
                changes.Add(ViewChange(declared.Name, DmProviderElementChangeType.Created));
                statements.Add(creation);
                continue;
            }

            storedHere.Remove(match);
            var isRenamed = !IsNameOf(match.Name, declared.Name);
            if (isRenamed)
            {
                changes.Add(ViewChange(declared.Name, DmProviderElementChangeType.Renamed, $"was '{match.Name}'"));
            }

            var (difference, isOutdated) = CompareView(existingTableName, declared, match, columns);
            if (match.View is null && applyChanges)
            {
                // It can be a view of the application, and MySQL cannot undo the change
                throw new InvalidOperationException(
                    $"The view '{match.Name}' exists already, and DapperMatic did not create it as a filtered view. Drop it, or give "
                        + $"the filtered view '{declared.Name}' of table '{table.TableName}' another name."
                );
            }

            if (difference is not null && !applyChanges && !isOutdated)
            {
                drift.Add(
                    Drift(
                        declared.Name,
                        Describe(declared),
                        match.View is null ? "another view" : Describe(match.View),
                        $"Filtered view '{declared.Name}' differs: {difference}."
                    )
                );
                difference = null;
            }

            if (difference is not null)
            {
                changes.Add(ViewChange(declared.Name, DmProviderElementChangeType.Changed, difference));
                statements.Add(creation);
                if (isRenamed)
                {
                    statements.Add(SqlDropView(schema, match.Name));
                }
            }
            else if (isRenamed)
            {
                statements.Add(SqlRenameFilteredView(schema, match.Name, declared.Name));
            }
        }

        foreach (var view in storedHere)
        {
            drift.Add(Drift(view.Name, "absent", Describe(view.View!), $"Filtered view '{view.Name}' is not in the model."));
        }

        var grants = own.OfType<DmMySqlGrant>()
            .GroupBy(g => (Role: DmMySqlUser.WithoutAnyHost(g.Role), On: g.On is null ? null : NormalizeName(g.On)))
            .Select(g => new DmMySqlGrant(
                g.Key.Role,
                g.Aggregate(DmMySqlTablePrivileges.None, (all, x) => all | x.Privileges),
                g.Key.On
            ))
            .ToList();
        foreach (var grant in grants)
        {
            var (missing, extra) = await GetGrantDifferencesAsync(
                    db,
                    schema,
                    grant.On ?? existingTableName,
                    grant.Role,
                    grant.Privileges,
                    tx,
                    cancellationToken
                )
                .ConfigureAwait(false);
            if (missing.Count > 0)
            {
                changes.Add(
                    new DmProviderElementChange(
                        ProviderType,
                        grant.Kind,
                        grant.Name,
                        DmProviderElementChangeType.Created,
                        string.Join(", ", missing)
                    )
                );
                statements.Add(SqlGrant(schema, grant.On ?? table.TableName, grant.Role, ToPrivileges(missing)));
            }

            if (extra.Count > 0)
            {
                drift.Add(
                    Drift(
                        grant.Name,
                        string.Join(", ", GetPrivilegeNames(grant.Privileges)),
                        string.Join(", ", extra),
                        $"'{grant.Role}' also has {string.Join(", ", extra)} on '{grant.On ?? table.TableName}', which the model does not grant."
                    )
                );
            }
        }

        // Permissions on the table itself go around the view
        foreach (var role in grants.Where(g => g.On is not null).Select(g => g.Role).Except(grants.Where(g => g.On is null).Select(g => g.Role)).ToList())
        {
            var (_, direct) = await GetGrantDifferencesAsync(
                    db,
                    schema,
                    existingTableName,
                    role,
                    DmMySqlTablePrivileges.None,
                    tx,
                    cancellationToken
                )
                .ConfigureAwait(false);
            if (direct.Count > 0)
            {
                drift.Add(
                    Drift(
                        role,
                        "permissions on the view only",
                        string.Join(", ", direct),
                        $"'{role}' has {string.Join(", ", direct)} on '{table.TableName}' itself, so the filtered view does not limit it."
                    )
                );
            }
        }

        await RequireTriggerSupportAsync(db, own.OfType<DmProviderTrigger>(), tx, cancellationToken).ConfigureAwait(false);
        await PlanTriggersAsync(
                db,
                table,
                existingTableName,
                applyChanges,
                applyDrops,
                changes,
                statements,
                drift,
                tx,
                cancellationToken
            )
            .ConfigureAwait(false);

        var plan = new DmProviderElementPlan
        {
            Changes = changes,
            Drift = drift,
            Ignored = [.. table.ProviderElements.Except(own)],
        };
        return (plan, statements);
    }

    /// <summary>
    /// Compares a declared view with the stored one.
    /// </summary>
    /// <returns>
    /// What differs, or null when they are equal, and whether only the table has changed since the view was created. The view
    /// then follows the table, as it needs no other rule.
    /// </returns>
    private (string? Difference, bool IsOutdated) CompareView(
        string existingTableName,
        DmMySqlFilteredView declared,
        MySqlStoredFilteredView stored,
        List<string> columns
    )
    {
        if (stored.View is null)
        {
            return ("it was not created by DapperMatic", false);
        }

        var different = new List<string>();
        if (stored.View.Where != declared.Where)
        {
            different.Add("condition");
        }

        if (stored.View.CheckWrites != declared.CheckWrites)
        {
            different.Add("check of written rows");
        }

        if (!stored.IsDefinerView)
        {
            different.Add("permissions it reads the table with");
        }

        var isOutdated = different.Count == 0;
        if (!NormalizeName(existingTableName).Equals(stored.TableName, StringComparison.OrdinalIgnoreCase))
        {
            different.Add("table");
        }

        if (!stored.Columns.SequenceEqual(columns, StringComparer.OrdinalIgnoreCase))
        {
            different.Add("columns");
        }

        return different.Count == 0 ? (null, false) : (string.Join(", ", different), isOutdated);
    }

    /// <summary>
    /// Refuses elements that contradict each other.
    /// </summary>
    private void CheckElements(DmTable table, List<DmProviderElement> own, List<string> dropped)
    {
        InvalidOperationException Refuse(string reason) => new($"The model for table '{table.TableName}' {reason}.");

        if (
            own.Find(e =>
                e
                    is not DmMySqlFilteredView
                        and not DmMySqlDroppedFilteredView
                        and not DmMySqlGrant
                        and not DmMySqlTrigger
                        and not DmDroppedTrigger
            )
            is { } unknown
        )
        {
            throw new NotSupportedException($"Table '{table.TableName}' has {unknown}, which the MySQL provider does not know.");
        }

        var names = StringComparer.OrdinalIgnoreCase;
        var views = own.OfType<DmMySqlFilteredView>().ToList();
        if (views.GroupBy(v => NormalizeName(v.Name), names).FirstOrDefault(g => g.Count() > 1) is { } twice)
        {
            throw Refuse($"has more than one filtered view '{twice.Key}'");
        }

        var current = views.Select(v => NormalizeName(v.Name)).ToHashSet(names);
        if (current.Contains(NormalizeName(table.TableName)))
        {
            throw Refuse("has a filtered view with the name of the table");
        }

        var previous = views.SelectMany(v => v.PreviousNames).Select(NormalizeName).ToList();
        if (previous.Find(current.Contains) is { } both)
        {
            throw Refuse($"has the filtered view '{both}', and also declares it as a previous name");
        }

        if (previous.GroupBy(p => p, names).FirstOrDefault(g => g.Count() > 1) is { } claimed)
        {
            throw Refuse($"has more than one filtered view with the previous name '{claimed.Key}'");
        }

        if (dropped.Find(d => current.Contains(NormalizeName(d)) || previous.Contains(NormalizeName(d), names)) is { } contradiction)
        {
            throw Refuse($"declares the filtered view '{contradiction}' as dropped, but still has it or renames it");
        }

        if (own.OfType<DmMySqlGrant>().FirstOrDefault(g => g.On is not null && !current.Contains(NormalizeName(g.On))) is { } grant)
        {
            throw Refuse($"gives '{grant.Role}' permissions on '{grant.On}', which is not one of its filtered views");
        }
    }

    private bool IsNameOf(string storedName, string declaredName) =>
        storedName.Equals(NormalizeName(declaredName), StringComparison.OrdinalIgnoreCase);

    private static string Describe(DmMySqlFilteredView view) =>
        $"where ({view.Where}){(view.CheckWrites ? ", checks written rows" : string.Empty)}";

    private static DmSchemaDrift Drift(string name, string expected, string actual, string description) =>
        new(DmSchemaElementType.ProviderElement, name, expected, actual, description);

    private DmProviderElementChange ViewChange(string name, DmProviderElementChangeType type, string? description = null) =>
        new(ProviderType, "filtered view", name, type, description);
}

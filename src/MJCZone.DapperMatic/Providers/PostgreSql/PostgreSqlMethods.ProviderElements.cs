using System.Data;
using System.Data.Common;
using MJCZone.DapperMatic.Models;

namespace MJCZone.DapperMatic.Providers.PostgreSql;

public partial class PostgreSqlMethods
{
    /// <inheritdoc/>
    public override Task<DmProviderElementPlan> GetProviderElementPlanAsync(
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
        async Task<DmProviderElementPlan> PlanAsync(IDbTransaction? transaction) =>
            (
                await PlanElementsAsync(
                        db,
                        table,
                        existingTableName,
                        applyChanges,
                        applyDrops,
                        transaction,
                        cancellationToken
                    )
                    .ConfigureAwait(false)
            ).Plan;

        // Comparing a policy needs a temporary table, and with it a transaction, which is rolled back
        return HasOwnElements(table)
            ? InTransactionAsync(db, tx, PlanAsync, commit: false, cancellationToken)
            : PlanAsync(tx);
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
        await ReadTypesAsync(db, schemaName, tables, tx, cancellationToken).ConfigureAwait(false);
        var (sql, parameters) = SqlGetTablesWithElements(schemaName);
        var rows = await QueryAsync<(
            string table_name,
            string owner_name,
            bool is_enabled,
            bool is_forced,
            bool has_policies,
            bool has_grants,
            bool has_exclusion_constraints
        )>(db, sql, parameters, tx: tx, cancellationToken: cancellationToken)
            .ConfigureAwait(false);
        foreach (var table in tables)
        {
            var row = rows.Find(r => r.table_name == table.TableName);
            if (row.is_enabled)
            {
                table.ProviderElements.Add(new DmPostgreSqlRowSecurity(row.is_forced));
            }

            if (row.has_policies)
            {
                table.ProviderElements.AddRange(
                    await GetPoliciesAsync(db, schemaName, table.TableName, null, tx, cancellationToken)
                        .ConfigureAwait(false)
                );
            }

            if (row.has_exclusion_constraints)
            {
                table.ProviderElements.AddRange(
                    await GetExclusionConstraintsAsync(db, schemaName, table.TableName, null, tx, cancellationToken)
                        .ConfigureAwait(false)
                );
            }

            if (row.has_grants)
            {
                // The owner of a table has every permission anyway
                var grants = await GetGrantsAsync(db, schemaName, table.TableName, tx, cancellationToken)
                    .ConfigureAwait(false);
                table.ProviderElements.AddRange(grants.Where(g => g.Role != row.owner_name));
            }
        }

        await ReadTriggersAsync(db, schemaName, tables, tx, cancellationToken).ConfigureAwait(false);
    }

    /// <inheritdoc/>
    public override Task<DmProviderElementPlan> ApplyProviderElementsAsync(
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
        async Task<DmProviderElementPlan> ApplyAsync(IDbTransaction? transaction)
        {
            var types = HasTypes(table)
                ? await ApplyTypesAsync(db, table, isAdditive: false, applySharedChanges, transaction, cancellationToken)
                    .ConfigureAwait(false)
                : null;
            var (plan, statements) = await PlanElementsAsync(
                    db,
                    table,
                    table.TableName,
                    applyChanges,
                    applyDrops,
                    transaction,
                    cancellationToken,
                    types
                )
                .ConfigureAwait(false);
            foreach (var sql in statements)
            {
                await ExecuteAsync(db, sql, tx: transaction, cancellationToken: cancellationToken)
                    .ConfigureAwait(false);
            }

            return plan;
        }

        return HasOwnElements(table)
            ? InTransactionAsync(db, tx, ApplyAsync, cancellationToken: cancellationToken)
            : ApplyAsync(tx);
    }

    /// <inheritdoc/>
    public override async Task<IReadOnlyList<(DmTable Table, DmProviderElementChange Change)>> ReleaseColumnsAsync(
        IDbConnection db,
        DmTable table,
        IReadOnlyList<DmTable> relatedTables,
        IReadOnlyCollection<string> columnNames,
        bool applyDrops,
        IDbTransaction? tx,
        CancellationToken cancellationToken = default
    )
    {
        ArgumentNullException.ThrowIfNull(table);
        ArgumentNullException.ThrowIfNull(relatedTables);
        var (sql, parameters) = SqlGetPoliciesOnColumns(table.SchemaName, table.TableName, columnNames);
        var users = await QueryAsync<(string schema_name, string table_name, string policy_name)>(
                db,
                sql,
                parameters,
                tx: tx,
                cancellationToken: cancellationToken
            )
            .ConfigureAwait(false);

        var released = new List<(DmTable Table, DmProviderElementChange Change)>(
            await ReleaseTriggersAsync(db, table, table.TableName, columnNames, applyDrops, tx, cancellationToken)
                .ConfigureAwait(false)
        );
        foreach (var group in users.GroupBy(u => GetSchemaQualifiedIdentifierName(u.schema_name, u.table_name)))
        {
            // The table itself comes first: the caller can have a copy of the model that is in the list
            var model = relatedTables
                .Prepend(table)
                .FirstOrDefault(t => GetSchemaQualifiedIdentifierName(t.SchemaName, t.TableName) == group.Key);
            if (model is null)
            {
                continue;
            }

            // Only what the model creates again or drops. Another policy blocks the change.
            var stored = await GetPoliciesAsync(db, model.SchemaName, model.TableName, null, tx, cancellationToken)
                .ConfigureAwait(false);
            var known = model
                .ProviderElements.OfType<DmPostgreSqlPolicy>()
                .Select(p =>
                    p.PreviousNames.Prepend(p.Name)
                        .Select(n => FindPolicy(stored, n))
                        .FirstOrDefault(found => found is not null)
                        ?.Name
                )
                .ToList();
            if (applyDrops && ReferenceEquals(model, table))
            {
                known.AddRange(
                    model
                        .ProviderElements.OfType<DmPostgreSqlDroppedPolicy>()
                        .Select(p => FindPolicy(stored, p.Name)?.Name)
                );
            }

            foreach (var name in group.Select(u => u.policy_name).Where(known.Contains))
            {
                await ExecuteAsync(
                        db,
                        SqlDropPolicy(model.SchemaName, model.TableName, name),
                        tx: tx,
                        cancellationToken: cancellationToken
                    )
                    .ConfigureAwait(false);
                released.Add((model, PolicyChange(name, DmProviderElementChangeType.Dropped)));
            }
        }

        return released;
    }

    /// <summary>
    /// Compares the PostgreSQL elements of a model with the database.
    /// </summary>
    /// <returns>The plan, and the statements that carry it out.</returns>
    private async Task<(DmProviderElementPlan Plan, List<string> Statements)> PlanElementsAsync(
        IDbConnection db,
        DmTable table,
        string existingTableName,
        bool applyChanges,
        bool applyDrops,
        IDbTransaction? tx,
        CancellationToken cancellationToken,
        TypePlan? types = null
    )
    {
        var schema = table.SchemaName;
        var own = table.ProviderElements.Where(e => e.ProviderType == ProviderType).ToList();
        var policies = own.OfType<DmPostgreSqlPolicy>().ToList();
        var dropped = own.OfType<DmPostgreSqlDroppedPolicy>().Select(p => p.Name).ToList();
        var droppedConstraints = own.OfType<DmPostgreSqlDroppedExclusionConstraint>().Select(c => c.Name).ToList();
        CheckElements(table, own);
        CheckNames(table, "policy", policies.ConvertAll(p => (p.Name, p.PreviousNames)), dropped);
        CheckNames(
            table,
            "exclusion constraint",
            [.. own.OfType<DmPostgreSqlExclusionConstraint>().Select(c => (c.Name, c.PreviousNames))],
            droppedConstraints
        );

        var changes = new List<DmProviderElementChange>();
        var statements = new List<string>();
        var drift = new List<DmSchemaDrift>();
        if (HasTypes(table))
        {
            types ??= await PlanTypesAsync(db, table, isAdditive: false, applyChanges, tx, cancellationToken)
                .ConfigureAwait(false);
            changes.AddRange(types.Changes);
            drift.AddRange(types.Drift);
            await ReportColumnTypesAsync(db, table, existingTableName, drift, tx, cancellationToken).ConfigureAwait(false);
        }

        var stored = await GetPoliciesAsync(db, schema, existingTableName, null, tx, cancellationToken)
            .ConfigureAwait(false);

        var rowSecurity = own.OfType<DmPostgreSqlRowSecurity>().ToList();
        if (policies.Count > 0 || rowSecurity.Count > 0)
        {
            var (isEnabled, isForced) = await GetRowSecurityAsync(db, schema, existingTableName, tx, cancellationToken)
                .ConfigureAwait(false);
            if (!isEnabled)
            {
                changes.Add(RowSecurityChange("enabled"));
                statements.Add(SqlSetRowSecurity(schema, existingTableName, isEnabled: true));
            }

            var force = rowSecurity.Exists(r => r.IsForced);
            if (force && !isForced)
            {
                changes.Add(RowSecurityChange("forced"));
                statements.Add(SqlForceRowSecurity(schema, existingTableName, isForced: true));
            }
            else if (isForced && !force)
            {
                drift.Add(
                    Drift(
                        "forced",
                        "not forced",
                        "forced",
                        "Row-level security also applies to the owner, which the model does not say."
                    )
                );
            }
        }

        // Pair each declared policy with the stored one, which a declared rename can have under an earlier name
        var pairs = new List<(DmPostgreSqlPolicy Declared, DmPostgreSqlPolicy Stored)>();
        foreach (var policy in policies)
        {
            var match = FindPolicy(stored, policy.Name);
            if (match is null)
            {
                match = policy.PreviousNames.Select(p => FindPolicy(stored, p)).FirstOrDefault(p => p is not null);
                if (match is not null)
                {
                    changes.Add(PolicyChange(policy.Name, DmProviderElementChangeType.Renamed, $"was '{match.Name}'"));
                    statements.Add(SqlRenamePolicy(schema, existingTableName, match.Name, policy.Name));
                }
            }

            if (match is null)
            {
                changes.Add(PolicyChange(policy.Name, DmProviderElementChangeType.Created));
                statements.Add(SqlCreatePolicy(schema, existingTableName, policy));
                continue;
            }

            stored.Remove(match);
            pairs.Add((policy, match));
        }

        var differences = await ComparePoliciesAsync(db, table, existingTableName, pairs, tx, cancellationToken)
            .ConfigureAwait(false);
        foreach (var (policy, match) in pairs)
        {
            if (!differences.TryGetValue(policy.Name, out var difference))
            {
                continue;
            }

            if (!applyChanges)
            {
                drift.Add(
                    Drift(
                        policy.Name,
                        Describe(schema, policy),
                        Describe(match),
                        $"Policy '{policy.Name}' differs: {difference}."
                    )
                );
                continue;
            }

            var currentName = IsNameOf(match.Name, policy.Name) ? match.Name : NormalizeName(policy.Name);
            changes.Add(PolicyChange(policy.Name, DmProviderElementChangeType.Changed, difference));
            statements.AddRange(GetPolicyChangeStatements(schema, existingTableName, match, currentName, policy));
        }

        foreach (var policy in stored)
        {
            if (!dropped.Exists(d => IsNameOf(policy.Name, d)))
            {
                drift.Add(
                    Drift(policy.Name, "absent", Describe(policy), $"Policy '{policy.Name}' is not in the model.")
                );
            }
            else if (applyDrops)
            {
                changes.Add(PolicyChange(policy.Name, DmProviderElementChangeType.Dropped));
                statements.Add(SqlDropPolicy(schema, existingTableName, policy.Name));
            }
            else
            {
                drift.Add(
                    Drift(
                        policy.Name,
                        "absent",
                        Describe(policy),
                        $"Policy '{policy.Name}' is declared as dropped but still exists."
                    )
                );
            }
        }

        if (
            own.Count > 0
            && policies.Count == 0
            && rowSecurity.Count == 0
            && stored.TrueForAll(p => dropped.Exists(d => IsNameOf(p.Name, d)))
        )
        {
            // Left on, because turning it off would show every row
            var (isEnabled, _) = await GetRowSecurityAsync(db, schema, existingTableName, tx, cancellationToken)
                .ConfigureAwait(false);
            if (isEnabled)
            {
                drift.Add(
                    Drift(
                        "enabled",
                        "off",
                        "on",
                        "Row-level security is on without any policy, so only the owner of the table sees rows."
                    )
                );
            }
        }

        await PlanExclusionConstraintsAsync(
                db,
                table,
                existingTableName,
                droppedConstraints,
                applyChanges,
                applyDrops,
                changes,
                statements,
                drift,
                tx,
                cancellationToken
            )
            .ConfigureAwait(false);

        var before = changes.Count;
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
        if (existingTableName == table.TableName)
        {
            statements.AddRange(
                await GetTriggerFunctionRenamesAsync(
                        db,
                        table,
                        changes.Skip(before).Select(c => c.Name),
                        tx,
                        cancellationToken
                    )
                    .ConfigureAwait(false)
            );
        }

        foreach (var group in own.OfType<DmPostgreSqlGrant>().GroupBy(g => IsPublicRole(g.Role) ? "PUBLIC" : g.Role))
        {
            var grant = new DmPostgreSqlGrant(
                group.Key,
                group.Aggregate(DmPostgreSqlTablePrivileges.None, (all, g) => all | g.Privileges)
            );
            var (grants, missing, extra) = await GetGrantStatementsAsync(
                    db,
                    schema,
                    existingTableName,
                    grant,
                    tx,
                    cancellationToken
                )
                .ConfigureAwait(false);
            if (grants.Count > 0)
            {
                changes.Add(
                    new DmProviderElementChange(
                        ProviderType,
                        grant.Kind,
                        grant.Role,
                        DmProviderElementChangeType.Created,
                        string.Join(", ", missing)
                    )
                );
                statements.AddRange(grants);
            }

            if (extra.Count > 0)
            {
                drift.Add(
                    Drift(
                        grant.Role,
                        string.Join(", ", GetPrivilegeNames(grant.Privileges)),
                        string.Join(", ", extra),
                        $"Role '{grant.Role}' also has {string.Join(", ", extra)}, which the model does not grant."
                    )
                );
            }
        }

        var plan = new DmProviderElementPlan
        {
            Changes = changes,
            Drift = drift,
            Blocked = types?.Blocked ?? [],
            Ignored = [.. table.ProviderElements.Except(own)],
        };
        return (plan, statements);
    }

    /// <summary>
    /// Compares the exclusion constraints of a model with the database, and adds what follows to the plan.
    /// </summary>
    private async Task PlanExclusionConstraintsAsync(
        IDbConnection db,
        DmTable table,
        string existingTableName,
        List<string> dropped,
        bool applyChanges,
        bool applyDrops,
        List<DmProviderElementChange> changes,
        List<string> statements,
        List<DmSchemaDrift> drift,
        IDbTransaction? tx,
        CancellationToken cancellationToken
    )
    {
        var schema = table.SchemaName;
        var stored = await GetExclusionConstraintsAsync(db, schema, existingTableName, null, tx, cancellationToken)
            .ConfigureAwait(false);
        foreach (var constraint in stored.Where(c => dropped.Exists(d => IsNameOf(c.Name, d))).ToList())
        {
            stored.Remove(constraint);
            if (applyDrops)
            {
                changes.Add(ConstraintChange(constraint.Name, DmProviderElementChangeType.Dropped));
                statements.Add(SqlDropExclusionConstraint(schema, existingTableName, constraint.Name));
            }
            else
            {
                drift.Add(
                    Drift(
                        constraint.Name,
                        "absent",
                        constraint.Definition,
                        $"Exclusion constraint '{constraint.Name}' is declared as dropped but still exists."
                    )
                );
            }
        }

        foreach (var declared in table.ProviderElements.OfType<DmPostgreSqlExclusionConstraint>())
        {
            // A declared rename can have it under an earlier name
            var match = declared
                .PreviousNames.Prepend(declared.Name)
                .Select(n => FindExclusionConstraint(stored, n))
                .FirstOrDefault(c => c is not null);
            if (match is null)
            {
                changes.Add(ConstraintChange(declared.Name, DmProviderElementChangeType.Created));
                statements.Add(SqlCreateExclusionConstraint(schema, existingTableName, declared));
                continue;
            }

            stored.Remove(match);
            var isRenamed = !IsNameOf(match.Name, declared.Name);
            if (isRenamed)
            {
                changes.Add(
                    ConstraintChange(declared.Name, DmProviderElementChangeType.Renamed, $"was '{match.Name}'")
                );
            }

            var (difference, isKnown) = await CompareExclusionConstraintAsync(
                    db,
                    table,
                    existingTableName,
                    declared,
                    match,
                    tx,
                    cancellationToken
                )
                .ConfigureAwait(false);
            if (difference is not null && isKnown && applyChanges)
            {
                changes.Add(ConstraintChange(declared.Name, DmProviderElementChangeType.Changed, difference));
                statements.Add(SqlDropExclusionConstraint(schema, existingTableName, match.Name));
                statements.Add(SqlCreateExclusionConstraint(schema, existingTableName, declared));
                continue;
            }

            if (difference is not null)
            {
                drift.Add(
                    Drift(
                        declared.Name,
                        declared.Definition,
                        match.Definition,
                        $"Exclusion constraint '{declared.Name}' differs: {difference}."
                    )
                );
            }

            if (isRenamed)
            {
                statements.Add(SqlRenameExclusionConstraint(schema, existingTableName, match.Name, declared.Name));
            }
        }

        foreach (var constraint in stored)
        {
            drift.Add(
                Drift(
                    constraint.Name,
                    "absent",
                    constraint.Definition,
                    $"Exclusion constraint '{constraint.Name}' is not in the model."
                )
            );
        }
    }

    /// <summary>
    /// Compares a declared exclusion constraint with the stored one, in the way that policies are compared.
    /// </summary>
    /// <returns>
    /// What differs, or null when they are equal, and whether that is known. It is not when the user may not create temporary tables.
    /// The constraint is not replaced then, because that locks the table while PostgreSQL checks all rows.
    /// </returns>
    private async Task<(string? Difference, bool IsKnown)> CompareExclusionConstraintAsync(
        IDbConnection db,
        DmTable table,
        string existingTableName,
        DmPostgreSqlExclusionConstraint declared,
        DmPostgreSqlExclusionConstraint stored,
        IDbTransaction? tx,
        CancellationToken cancellationToken
    )
    {
        if (declared.Definition == stored.Definition)
        {
            return (null, true);
        }

        const string savepoint = "dm_compare_constraint";
        string? difference;
        var isKnown = true;
        await ExecuteAsync(db, $"SAVEPOINT {savepoint}", tx: tx, cancellationToken: cancellationToken)
            .ConfigureAwait(false);
        try
        {
            await ExecuteAsync(
                    db,
                    SqlCreateComparisonTable(table.SchemaName, existingTableName, table.TableName),
                    tx: tx,
                    cancellationToken: cancellationToken
                )
                .ConfigureAwait(false);
            await ExecuteAsync(
                    db,
                    SqlCreateExclusionConstraint(TemporarySchema, table.TableName, declared),
                    tx: tx,
                    cancellationToken: cancellationToken
                )
                .ConfigureAwait(false);
            var rewritten = await ExecuteScalarAsync<string>(
                    db,
                    SqlGetComparedExclusionConstraint(table.TableName),
                    tx: tx,
                    cancellationToken: cancellationToken
                )
                .ConfigureAwait(false);
            difference = rewritten == stored.Definition ? null : "definition";
        }
        catch (DbException ex) when (!DmDatabaseErrors.IsDeadlock(ex))
        {
            // Applying a definition with an error gives that error
            difference = $"could not be compared: {ex.Message}";
            isKnown = DmDatabaseErrors.Classify(ex) != DmDatabaseErrorKind.PermissionDenied;
        }

        await ExecuteAsync(db, $"ROLLBACK TO SAVEPOINT {savepoint}", tx: tx, cancellationToken: cancellationToken)
            .ConfigureAwait(false);
        await ExecuteAsync(db, $"RELEASE SAVEPOINT {savepoint}", tx: tx, cancellationToken: cancellationToken)
            .ConfigureAwait(false);
        return (difference, isKnown);
    }

    /// <summary>
    /// Compares declared policies with the stored ones. PostgreSQL rewrites conditions, so the text is not comparable: it is
    /// given the declared policies too, on an empty temporary table, and the two rewritten texts are compared.
    /// </summary>
    /// <returns>What differs, by the declared name of the policy. Equal policies are left out.</returns>
    private async Task<Dictionary<string, string>> ComparePoliciesAsync(
        IDbConnection db,
        DmTable table,
        string existingTableName,
        List<(DmPostgreSqlPolicy Declared, DmPostgreSqlPolicy Stored)> pairs,
        IDbTransaction? tx,
        CancellationToken cancellationToken
    )
    {
        var differences = new Dictionary<string, string>(StringComparer.Ordinal);
        if (pairs.Count == 0)
        {
            return differences;
        }

        const string savepoint = "dm_compare_policies";
        await ExecuteAsync(db, $"SAVEPOINT {savepoint}", tx: tx, cancellationToken: cancellationToken)
            .ConfigureAwait(false);
        foreach (var (declared, stored) in pairs)
        {
            try
            {
                await ExecuteAsync(
                        db,
                        SqlCreateComparisonTable(table.SchemaName, existingTableName, table.TableName),
                        tx: tx,
                        cancellationToken: cancellationToken
                    )
                    .ConfigureAwait(false);
                await ExecuteAsync(
                        db,
                        SqlCreatePolicyForComparison(table.SchemaName, table.TableName, declared),
                        tx: tx,
                        cancellationToken: cancellationToken
                    )
                    .ConfigureAwait(false);
                var (sql, parameters) = SqlComparePolicy(
                    table.SchemaName,
                    existingTableName,
                    stored.Name,
                    table.TableName,
                    declared.Name
                );
                var same = (
                    await QueryAsync<(bool command, bool kind, bool roles, bool condition, bool check)>(
                            db,
                            sql,
                            parameters,
                            tx: tx,
                            cancellationToken: cancellationToken
                        )
                        .ConfigureAwait(false)
                ).Single();
                List<string> different =
                [
                    .. same.command ? Array.Empty<string>() : ["command"],
                    .. same.kind ? Array.Empty<string>() : ["restrictive or not"],
                    .. same.roles ? Array.Empty<string>() : ["roles"],
                    .. same.condition ? Array.Empty<string>() : ["USING"],
                    .. same.check ? Array.Empty<string>() : ["WITH CHECK"],
                ];
                if (different.Count > 0)
                {
                    differences[declared.Name] = string.Join(", ", different);
                }
            }
            catch (DbException ex) when (!DmDatabaseErrors.IsDeadlock(ex))
            {
                // A column that is not there yet, a role that does not exist, or no permission to create temporary tables.
                // Applying the policy anyway is always correct, and gives the error if there is one.
                differences[declared.Name] = $"could not be compared: {ex.Message}";
            }

            await ExecuteAsync(db, $"ROLLBACK TO SAVEPOINT {savepoint}", tx: tx, cancellationToken: cancellationToken)
                .ConfigureAwait(false);
        }

        await ExecuteAsync(db, $"RELEASE SAVEPOINT {savepoint}", tx: tx, cancellationToken: cancellationToken)
            .ConfigureAwait(false);
        return differences;
    }

    /// <summary>
    /// Refuses elements that this provider does not know.
    /// </summary>
    private static void CheckElements(DmTable table, List<DmProviderElement> own)
    {
        if (
            own.Find(e =>
                e
                    is not DmPostgreSqlPolicy
                        and not DmPostgreSqlDroppedPolicy
                        and not DmPostgreSqlRowSecurity
                        and not DmPostgreSqlGrant
                        and not DmPostgreSqlExclusionConstraint
                        and not DmPostgreSqlDroppedExclusionConstraint
                        and not DmPostgreSqlEnum
                        and not DmPostgreSqlDomain
                        and not DmPostgreSqlExtension
                        and not DmPostgreSqlTrigger
                        and not DmDroppedTrigger
            ) is
            { } unknown
        )
        {
            throw new NotSupportedException(
                $"Table '{table.TableName}' has {unknown}, which the PostgreSQL provider does not know."
            );
        }
    }

    /// <summary>
    /// Refuses declarations of one kind of element that contradict each other.
    /// </summary>
    private void CheckNames(
        DmTable table,
        string kind,
        List<(string Name, IReadOnlyList<string> PreviousNames)> declared,
        List<string> dropped
    )
    {
        InvalidOperationException Refuse(string reason) => new($"The model for table '{table.TableName}' {reason}.");

        var names = declared.ConvertAll(p => NormalizeName(p.Name));
        if (names.GroupBy(n => n).FirstOrDefault(g => g.Count() > 1) is { } twice)
        {
            throw Refuse($"declares the {kind} '{twice.Key}' more than once");
        }

        var previous = declared.SelectMany(p => p.PreviousNames).Select(NormalizeName).ToList();
        if (previous.Find(names.Contains) is { } both)
        {
            throw Refuse($"has the {kind} '{both}', and also declares it as a previous name");
        }

        if (dropped.Find(d => names.Concat(previous).Contains(NormalizeName(d))) is { } contradiction)
        {
            throw Refuse($"declares the {kind} '{contradiction}' as dropped, but still has it or renames it");
        }
    }

    private bool IsNameOf(string storedName, string declaredName) =>
        storedName.Equals(declaredName, StringComparison.OrdinalIgnoreCase)
        || storedName == NormalizeName(declaredName);

    private string Describe(string? schemaName, DmPostgreSqlPolicy policy) =>
        DescribeHeader(policy) + SqlPolicyBody(schemaName, policy);

    private string Describe(DmPostgreSqlPolicy stored)
    {
        var roles = stored.Roles.Count == 0 ? "PUBLIC" : string.Join(", ", stored.Roles.Select(QuoteRole));
        return $"{DescribeHeader(stored)} TO {roles}"
            + (stored.Using is null ? string.Empty : $" USING ({stored.Using})")
            + (stored.WithCheck is null ? string.Empty : $" WITH CHECK ({stored.WithCheck})");
    }

    private static string DescribeHeader(DmPostgreSqlPolicy policy) =>
        (policy.IsRestrictive ? "RESTRICTIVE " : string.Empty) + $"FOR {policy.Command.ToString().ToUpperInvariant()}";

    private static DmSchemaDrift Drift(string name, string expected, string actual, string description) =>
        new(DmSchemaElementType.ProviderElement, name, expected, actual, description);

    private DmProviderElementChange PolicyChange(
        string name,
        DmProviderElementChangeType type,
        string? description = null
    ) => new(ProviderType, "policy", name, type, description);

    private DmProviderElementChange ConstraintChange(
        string name,
        DmProviderElementChangeType type,
        string? description = null
    ) => new(ProviderType, "exclusion constraint", name, type, description);

    private DmProviderElementChange RowSecurityChange(string name) =>
        new(ProviderType, "row-level security", name, DmProviderElementChangeType.Created);
}

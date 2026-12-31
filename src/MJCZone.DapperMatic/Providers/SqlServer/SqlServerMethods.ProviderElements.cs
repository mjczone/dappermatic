using System.Data;
using MJCZone.DapperMatic.Models;

namespace MJCZone.DapperMatic.Providers.SqlServer;

public partial class SqlServerMethods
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
        var (sql, parameters) = SqlGetTablesWithElements(schemaName);
        var rows = await QueryAsync<(
            string Table,
            bool HasPolicies,
            bool HasGrants,
            bool HasNonclusteredKey,
            bool HasClusteredKey
        )>(db, sql, parameters, tx: tx, cancellationToken: cancellationToken)
            .ConfigureAwait(false);
        foreach (var table in tables)
        {
            var row = rows.Find(r => r.Table == table.TableName);
            if (row.HasNonclusteredKey)
            {
                table.ProviderElements.Add(new DmSqlServerNonclusteredPrimaryKey());
            }

            if (row.HasPolicies)
            {
                table.ProviderElements.AddRange(
                    await GetPoliciesAsync(db, schemaName, table.TableName, null, tx, cancellationToken)
                        .ConfigureAwait(false)
                );
            }

            if (row.HasGrants)
            {
                table.ProviderElements.AddRange(
                    await GetGrantsAsync(db, schemaName, table.TableName, tx, cancellationToken).ConfigureAwait(false)
                );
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
            var (plan, statements) = await PlanElementsAsync(
                    db,
                    table,
                    table.TableName,
                    applyChanges,
                    applyDrops,
                    transaction,
                    cancellationToken
                )
                .ConfigureAwait(false);
            foreach (var sql in statements)
            {
                await ExecuteAsync(db, sql, tx: transaction, cancellationToken: cancellationToken).ConfigureAwait(false);
            }

            return plan;
        }

        return HasOwnElements(table) ? InTransactionAsync(db, tx, ApplyAsync, cancellationToken: cancellationToken) : ApplyAsync(tx);
    }

    /// <inheritdoc/>
    /// <remarks>SQL Server refuses every alteration of a column that a policy uses, also one that only allows nulls.</remarks>
    public override bool NeedsRelease(DmColumnAlteration alteration) => true;

    /// <inheritdoc/>
    public override Task<IReadOnlyList<(DmTable Table, DmProviderElementChange Change)>> ReleaseForRenamesAsync(
        IDbConnection db,
        DmTable table,
        string existingTableName,
        IReadOnlyList<DmTable> relatedTables,
        IReadOnlyCollection<string> columnNames,
        bool applyDrops,
        IDbTransaction? tx,
        CancellationToken cancellationToken = default
    )
    {
        ArgumentNullException.ThrowIfNull(table);
        ArgumentNullException.ThrowIfNull(existingTableName);
        return ReleaseAsync(
            db,
            new DmChangeRelease(table, relatedTables, applyDrops),
            existingTableName,
            existingTableName.Equals(table.TableName, StringComparison.OrdinalIgnoreCase) ? columnNames : null,
            tx,
            cancellationToken
        );
    }

    /// <inheritdoc/>
    public override Task<IReadOnlyList<(DmTable Table, DmProviderElementChange Change)>> ReleaseColumnsAsync(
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
        return ReleaseAsync(
            db,
            new DmChangeRelease(table, relatedTables, applyDrops),
            table.TableName,
            columnNames,
            tx,
            cancellationToken
        );
    }

    /// <summary>
    /// Drops the policies of the models that use a table.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="release">The models.</param>
    /// <param name="existingTableName">The name the table has now.</param>
    /// <param name="columnNames">The columns that are about to change, or null for the whole table.</param>
    /// <param name="tx">The database transaction.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The policies that were dropped, each with its model.</returns>
    private async Task<IReadOnlyList<(DmTable Table, DmProviderElementChange Change)>> ReleaseAsync(
        IDbConnection db,
        DmChangeRelease release,
        string existingTableName,
        IReadOnlyCollection<string>? columnNames,
        IDbTransaction? tx,
        CancellationToken cancellationToken
    )
    {
        if (columnNames is { Count: 0 })
        {
            return [];
        }

        // SQL Server does not mind a trigger when its table gets another name
        var released = new List<(DmTable Table, DmProviderElementChange Change)>(
            await ReleaseTriggersAsync(
                    db,
                    release.Table,
                    existingTableName,
                    columnNames ?? [],
                    release.AppliesDrops,
                    tx,
                    cancellationToken
                )
                .ConfigureAwait(false)
        );

        var dependents = (
            await GetDependentsAsync(db, release.Table.SchemaName, existingTableName, tx, cancellationToken).ConfigureAwait(false)
        )
            .Where(d => columnNames is null || columnNames.Contains(d.ColumnName, StringComparer.OrdinalIgnoreCase))
            .Select(d => d.DependentId)
            .ToHashSet();
        foreach (
            var (model, stored) in await GetReleasablePoliciesAsync(db, release, existingTableName, tx, cancellationToken)
                .ConfigureAwait(false)
        )
        {
            if (!GetObjectIds(stored).Any(dependents.Contains))
            {
                continue;
            }

            await ExecuteTogetherAsync(db, GetPolicyDropStatements(stored), tx, cancellationToken).ConfigureAwait(false);
            released.Add((model, PolicyChange(stored.Policy.Name, DmProviderElementChangeType.Dropped)));
        }

        return released;
    }

    /// <summary>
    /// Finds the policies that the models create again or drop. Another policy blocks the change.
    /// </summary>
    private async Task<List<(DmTable Model, SqlServerStoredPolicy Stored)>> GetReleasablePoliciesAsync(
        IDbConnection db,
        DmChangeRelease release,
        string existingTableName,
        IDbTransaction? tx,
        CancellationToken cancellationToken
    )
    {
        // The table itself comes first: the caller can have a copy of the model that is in the list
        var models = release
            .RelatedTables.Prepend(release.Table)
            .DistinctBy(t => GetSchemaQualifiedIdentifierName(t.SchemaName, t.TableName), StringComparer.OrdinalIgnoreCase)
            .Where(HasOwnElements);
        var policies = new List<(DmTable Model, SqlServerStoredPolicy Stored)>();
        foreach (var model in models)
        {
            var isTable = ReferenceEquals(model, release.Table);
            var stored = await GetStoredPoliciesAsync(
                    db,
                    model.SchemaName,
                    isTable ? existingTableName : model.TableName,
                    null,
                    tx,
                    cancellationToken
                )
                .ConfigureAwait(false);
            var names = model
                .ProviderElements.OfType<DmSqlServerPolicy>()
                .Select(p => GetNames(model, p).FirstOrDefault(n => FindPolicy(stored, n) is not null));
            if (release.AppliesDrops && isTable)
            {
                names = names.Concat(model.ProviderElements.OfType<DmSqlServerDroppedPolicy>().Select(p => p.Name));
            }

            policies.AddRange(
                names
                    .Where(n => n is not null)
                    .Select(n => FindPolicy(stored, n!))
                    .Where(p => p is { CoversOtherTables: false })
                    .DistinctBy(p => p!.Id)
                    .Select(p => (model, p!))
            );
        }

        return policies;
    }

    /// <summary>
    /// Compares the SQL Server elements of a model with the database.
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
        var dropped = own.OfType<DmSqlServerDroppedPolicy>().Select(p => p.Name).ToList();
        CheckElements(table, own, dropped);

        var changes = new List<DmProviderElementChange>();
        var statements = new List<string>();
        var drift = new List<DmSchemaDrift>();
        var stored = await GetStoredPoliciesAsync(db, schema, existingTableName, null, tx, cancellationToken).ConfigureAwait(false);

        // Drops come first, since SQL Server applies only one policy to a table
        foreach (var policy in stored.Where(p => dropped.Exists(d => IsNameOf(p.Policy.Name, d))).ToList())
        {
            stored.Remove(policy);
            if (applyDrops)
            {
                changes.Add(PolicyChange(policy.Policy.Name, DmProviderElementChangeType.Dropped));
                statements.AddRange(GetPolicyDropStatements(policy));
            }
            else
            {
                drift.Add(
                    Drift(
                        policy.Policy.Name,
                        "absent",
                        Describe(policy.Policy),
                        $"Policy '{policy.Policy.Name}' is declared as dropped but still exists."
                    )
                );
            }
        }

        if (own.OfType<DmSqlServerPolicy>().FirstOrDefault() is { } declared)
        {
            var columns = await GetPolicyColumnsAsync(db, schema, existingTableName, tx, cancellationToken).ConfigureAwait(false);
            var creation = GetPolicyCreationStatements(schema, existingTableName, table.TableName, declared, columns);

            // A declared rename can have it under an earlier name
            var match = GetNames(table, declared).Select(n => FindPolicy(stored, n)).FirstOrDefault(p => p is not null);
            if (match is null)
            {
                changes.Add(PolicyChange(declared.Name, DmProviderElementChangeType.Created));
                statements.AddRange(creation);
            }
            else
            {
                stored.Remove(match);
                var isRenamed = !IsNameOf(match.Policy.Name, declared.Name);
                if (isRenamed)
                {
                    changes.Add(
                        PolicyChange(declared.Name, DmProviderElementChangeType.Renamed, $"was '{match.Policy.Name}'")
                    );
                }

                var difference = ComparePolicy(table, declared, match, columns);
                if (difference is not null && !applyChanges)
                {
                    drift.Add(
                        Drift(
                            declared.Name,
                            Describe(declared),
                            Describe(match.Policy),
                            $"Policy '{declared.Name}' differs: {difference}."
                        )
                    );
                }
                else if (difference is not null)
                {
                    changes.Add(PolicyChange(declared.Name, DmProviderElementChangeType.Changed, difference));
                }

                if (difference is not null && applyChanges)
                {
                    statements.AddRange(GetPolicyDropStatements(match));
                    statements.AddRange(creation);
                }
                else if (isRenamed)
                {
                    statements.AddRange(
                        GetPolicyRenameStatements(schema, existingTableName, table.TableName, match, declared.Name, columns)
                    );
                }
            }

            if (statements.Count > 0 && declared.IsEnabled && stored.Find(p => p.Policy.IsEnabled) is { } other)
            {
                throw new InvalidOperationException(
                    $"Table '{table.TableName}' already has the policy '{other.SchemaName}.{other.Policy.Name}', and SQL Server applies "
                        + $"only one, so '{declared.Name}' cannot be added. Declare the other one as dropped, or as a previous name."
                );
            }
        }

        foreach (var policy in stored)
        {
            drift.Add(
                Drift(
                    policy.Policy.Name,
                    "absent",
                    Describe(policy.Policy),
                    $"Policy '{policy.Policy.Name}' is not in the model."
                )
            );
        }

        var (keySql, keyParameters) = SqlGetTablesWithElements(schema, NormalizeName(existingTableName));
        var key = (
            await QueryAsync<(string Table, bool HasPolicies, bool HasGrants, bool IsNonclustered, bool IsClustered)>(
                    db,
                    keySql,
                    keyParameters,
                    tx: tx,
                    cancellationToken: cancellationToken
                )
                .ConfigureAwait(false)
        ).FirstOrDefault();
        if (HasNonclusteredPrimaryKey(table) ? key.IsClustered : key.IsNonclustered)
        {
            var (expected, actual) = key.IsClustered ? ("nonclustered", "clustered") : ("clustered", "nonclustered");
            drift.Add(
                Drift(
                    "primary key",
                    expected,
                    actual,
                    $"The primary key is {actual}. SQL Server cannot change that: drop the key, and create it again."
                )
            );
        }

        foreach (var group in own.OfType<DmSqlServerGrant>().GroupBy(g => g.Role, StringComparer.OrdinalIgnoreCase))
        {
            var grant = new DmSqlServerGrant(
                group.Key,
                group.Aggregate(DmSqlServerTablePrivileges.None, (all, g) => all | g.Privileges)
            );
            var (missing, extra, denied) = await GetGrantDifferencesAsync(
                    db,
                    schema,
                    existingTableName,
                    grant,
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
                        grant.Role,
                        DmProviderElementChangeType.Created,
                        string.Join(", ", missing)
                    )
                );
                statements.Add(SqlChangePermissions("GRANT", schema, existingTableName, grant.Role, ToPrivileges(missing)));
            }

            if (denied.Count > 0)
            {
                drift.Add(
                    Drift(
                        grant.Role,
                        string.Join(", ", GetPrivilegeNames(grant.Privileges)),
                        $"denied {string.Join(", ", denied)}",
                        $"Role '{grant.Role}' is denied {string.Join(", ", denied)}, which overrides what the model grants."
                    )
                );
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
    /// Compares a declared policy with the stored one. SQL Server keeps the text of a function, so the texts are compared.
    /// </summary>
    /// <returns>What differs, or null when they are equal.</returns>
    private string? ComparePolicy(
        DmTable table,
        DmSqlServerPolicy declared,
        SqlServerStoredPolicy stored,
        IReadOnlyList<(string Name, string SqlType, string? Collation)> columns
    )
    {
        bool IsSame(string condition, SqlServerStoredPredicate predicate)
        {
            if (predicate.Condition is null)
            {
                return condition == predicate.DeclarableCondition;
            }

            var used = GetColumnsInCondition(condition, columns);
            var text = SqlCreatePolicyFunction(table.SchemaName, predicate.FunctionName!, table.TableName, condition, used);
            var call = SqlCallPolicyFunction(table.SchemaName, predicate.FunctionName!, used);
            return text == predicate.FunctionText
                && call.Equals(
                    predicate.Definition.Replace(", ", ",", StringComparison.Ordinal),
                    StringComparison.OrdinalIgnoreCase
                );
        }

        var different = new List<string>();
        foreach (var (kind, _, getCondition) in _predicates)
        {
            var condition = getCondition(declared);
            var predicate = stored.Predicates.FirstOrDefault(p => p.Kind == kind);
            if (condition is null != predicate is null || (condition is not null && !IsSame(condition, predicate!)))
            {
                different.Add(kind);
            }
        }

        if (declared.IsEnabled != stored.Policy.IsEnabled)
        {
            different.Add("enabled or not");
        }

        return different.Count == 0 ? null : string.Join(", ", different);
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
                    is not DmSqlServerPolicy
                        and not DmSqlServerDroppedPolicy
                        and not DmSqlServerGrant
                        and not DmSqlServerNonclusteredPrimaryKey
                        and not DmSqlServerTrigger
                        and not DmDroppedTrigger
            ) is
            { } unknown
        )
        {
            throw new NotSupportedException($"Table '{table.TableName}' has {unknown}, which the SQL Server provider does not know.");
        }

        var policies = own.OfType<DmSqlServerPolicy>().ToList();
        if (policies.Count > 1)
        {
            throw Refuse("declares more than one policy, and SQL Server applies only one to a table");
        }

        var names = StringComparer.OrdinalIgnoreCase;
        if (policies.SelectMany(p => p.PreviousNames.Where(n => IsNameOf(p.Name, n))).FirstOrDefault() is { } both)
        {
            throw Refuse($"has the policy '{both}', and also declares it as a previous name");
        }

        var kept = policies.SelectMany(p => p.PreviousNames.Prepend(p.Name)).Select(NormalizeName).ToHashSet(names);
        if (dropped.Find(d => kept.Contains(NormalizeName(d))) is { } contradiction)
        {
            throw Refuse($"declares the policy '{contradiction}' as dropped, but still has it or renames it");
        }
    }

    /// <summary>
    /// Gets the name of a policy, then the names it has had before. A policy that is named after its table was renamed with it.
    /// </summary>
    private static IEnumerable<string> GetNames(DmTable table, DmSqlServerPolicy policy)
    {
        IEnumerable<string> names = policy.PreviousNames.Prepend(policy.Name);
        return policy.Name.Equals(DbProviderUtils.GeneratePolicyName(table.TableName), StringComparison.OrdinalIgnoreCase)
            ? names.Concat(table.PreviousNames.Select(DbProviderUtils.GeneratePolicyName))
            : names;
    }

    private static IEnumerable<int> GetObjectIds(SqlServerStoredPolicy stored) =>
        stored.OwnFunctions.Select(f => f.Id).Prepend(stored.Id);

    private bool IsNameOf(string storedName, string declaredName) =>
        storedName.Equals(declaredName, StringComparison.OrdinalIgnoreCase)
        || storedName.Equals(NormalizeName(declaredName), StringComparison.OrdinalIgnoreCase);

    private static string Describe(DmSqlServerPolicy policy) =>
        string.Join(
            ", ",
            _predicates
                .Where(p => p.Condition(policy) is not null)
                .Select(p => $"{p.Kind} ({p.Condition(policy)})")
                .Append(policy.IsEnabled ? "on" : "off")
        );

    private static DmSchemaDrift Drift(string name, string expected, string actual, string description) =>
        new(DmSchemaElementType.ProviderElement, name, expected, actual, description);

    private DmProviderElementChange PolicyChange(string name, DmProviderElementChangeType type, string? description = null) =>
        new(ProviderType, "policy", name, type, description);

    /// <summary>
    /// Determines whether the primary key of a model is nonclustered, which it also is when an index is clustered.
    /// </summary>
    private static bool HasNonclusteredPrimaryKey(DmTable table) =>
        table.ProviderElements.Exists(e => e is DmSqlServerNonclusteredPrimaryKey)
        || table.Indexes.Exists(i => i is DmSqlServerIndex { IsClustered: true });
}

using System.Data;
using Dapper;
using MJCZone.DapperMatic.DataAnnotations;
using MJCZone.DapperMatic.Migrations;
using MJCZone.DapperMatic.Models;
using Npgsql;

namespace MJCZone.DapperMatic.Tests.ProviderDDLTests;

public abstract partial class PostgreSqlDatabaseMethodsTests<TDatabaseFixture>
{
    private const string Org = "organization_id = rls.current_org_id()";
    private const string User = "user_id = rls.current_user_id()";

    private static readonly Guid Org1 = Guid.Parse("11111111-1111-1111-1111-111111111111");
    private static readonly Guid Org2 = Guid.Parse("22222222-2222-2222-2222-222222222222");

    /// <summary>
    /// Every policy of docs/guide/row-level-security.md, as a model. They are all created, and a second look finds nothing
    /// to change, although PostgreSQL stores each condition in its own words.
    /// </summary>
    [Fact]
    public async Task Every_policy_of_the_guide_is_created_and_compares_as_equal_Async()
    {
        using var db = await OpenPolicyDatabaseAsync();
        DmPostgreSqlPolicy Member(string name) => new(name, Org, Org);
        DmPostgreSqlPolicy Read(string name) => new(name, Org, command: DmPostgreSqlPolicyCommand.Select);
        DmPostgreSqlPolicy Insert(string name) => new(name, null, Org, DmPostgreSqlPolicyCommand.Insert);
        const string ownInOrg = $"{Org} AND {User}";
        const string order = "EXISTS (SELECT 1 FROM {schema}.orders o WHERE o.id = order_lines.order_id)";

        DmTable[] tables =
        [
            Guide("projects", Member("org_member"), new DmPostgreSqlPolicy("reporting_read", "true", command: DmPostgreSqlPolicyCommand.Select, roles: ["reporting"])),
            Guide("audit_events", Read("org_read"), Insert("org_append")),
            Guide("invoices", Read("org_read")),
            Guide(
                "templates",
                new DmPostgreSqlPolicy("org_or_global_read", $"{Org} OR organization_id IS NULL", command: DmPostgreSqlPolicyCommand.Select),
                Insert("org_insert"),
                new DmPostgreSqlPolicy("org_update", Org, Org, DmPostgreSqlPolicyCommand.Update),
                new DmPostgreSqlPolicy("org_delete", Org, command: DmPostgreSqlPolicyCommand.Delete)
            ),
            Guide(
                "countries",
                new DmPostgreSqlPolicy("catalog_read", "true", command: DmPostgreSqlPolicyCommand.Select),
                new DmPostgreSqlPolicy("catalog_write", "true", "true", roles: ["catalog_admin"])
            ),
            Guide("user_settings", new DmPostgreSqlPolicy("own_rows", User, User)),
            Guide("drafts", new DmPostgreSqlPolicy("own_rows_in_org", ownInOrg, ownInOrg)),
            Guide("comments", Read("org_read"), new DmPostgreSqlPolicy("author_write", ownInOrg, ownInOrg)),
            Guide("job_queue", new DmPostgreSqlPolicy("service_only", "true", "true", roles: ["service"])),
            Guide(
                "sites",
                new DmPostgreSqlPolicy(
                    "any_of_my_orgs",
                    "organization_id = ANY (rls.current_org_ids())",
                    "organization_id = ANY (rls.current_org_ids())"
                )
            ),
            Guide("order_lines", new DmPostgreSqlPolicy("through_order", order, order)),
            Guide("orders", Member("org_member")),
            Guide("memberships", new DmPostgreSqlPolicy("own_memberships", User, command: DmPostgreSqlPolicyCommand.Select)),
            Guide(
                "documents",
                Read("org_read"),
                new DmPostgreSqlPolicy(
                    "admin_delete",
                    """
                    organization_id = rls.current_org_id()
                    AND EXISTS (
                      SELECT 1 FROM {schema}.memberships m
                      WHERE m.organization_id = documents.organization_id
                        AND m.user_id = rls.current_user_id()
                        AND m.role = 'admin'
                    )
                    """,
                    command: DmPostgreSqlPolicyCommand.Delete
                )
            ),
            Guide("articles", new DmPostgreSqlPolicy("published_or_own", $"is_published OR {Org}", command: DmPostgreSqlPolicyCommand.Select)),
            Guide(
                "ledger_entries",
                Read("org_read"),
                Insert("org_insert"),
                new DmPostgreSqlPolicy("open_update", $"{Org} AND NOT is_posted", Org, DmPostgreSqlPolicyCommand.Update),
                new DmPostgreSqlPolicy("open_delete", $"{Org} AND NOT is_posted", command: DmPostgreSqlPolicyCommand.Delete)
            ),
            Guide(
                "contracts",
                new DmPostgreSqlPolicy("org_boundary", Org, Org, roles: ["dm_app"], isRestrictive: true),
                new DmPostgreSqlPolicy("owner_access", User, User),
                new DmPostgreSqlPolicy("shared_read", "is_shared", command: DmPostgreSqlPolicyCommand.Select)
            ),
        ];

        // "order_lines" comes before "orders", which its policy reads
        var result = await PolicyMigrator(tables).MigrateAsync(db);
        Assert.True(result.IsComplete);

        foreach (var table in tables)
        {
            var policies = table.ProviderElements.OfType<DmPostgreSqlPolicy>().ToList();
            var stored = await db.PostgreSql().GetPoliciesAsync("rls", table.TableName);
            Assert.Equal(policies.Select(p => p.Name).Order(), stored.Select(p => p.Name).Order());
            foreach (var policy in policies)
            {
                var match = stored.Single(p => p.Name == policy.Name);
                Assert.Equal(policy.Command, match.Command);
                Assert.Equal(policy.IsRestrictive, match.IsRestrictive);
                Assert.Equal(policy.Roles, match.Roles);
            }

            Assert.Equal((true, false), await db.PostgreSql().GetRowSecurityAsync("rls", table.TableName));
            var plan = await db.GetTableReconciliationPlanAsync(table, applySafeAlterations: true, applyDrops: true);
            Assert.False(plan.HasChanges, string.Join("; ", plan.ProviderElementChanges));
            Assert.Empty(plan.Drift);
        }

        var forced = await PolicyMigrator(tables).MigrateAsync(db, force: true);
        Assert.All(forced.Tables, t => Assert.False(t.Reconciliation!.Changed));

        // What was read creates the same tables again. The policies of other tables use the two that are left out.
        foreach (var name in tables.Select(t => t.TableName).Where(n => n is not ("orders" or "memberships")))
        {
            var read = await AssertCreatesTheSameAgainAsync(db, "rls", name);
            Assert.NotEmpty(read.ProviderElements);
        }
    }

    /// <summary>
    /// A table can be copied to a database that does not have its roles, once its provider elements are cleared.
    /// </summary>
    [Fact]
    public async Task A_table_can_be_copied_without_the_roles_that_it_names_Async()
    {
        using var db = await OpenPolicyDatabaseAsync();
        var pg = db.PostgreSql();
        await pg.CreateRoleIfNotExistsAsync("dm_gone");
        var table = new DmTable("rls", "copied", [new DmColumn("id", typeof(int), isPrimaryKey: true)])
        {
            ProviderElements = [new DmPostgreSqlPolicy("own", "id > 0", roles: ["dm_gone"])],
        };
        await db.CreateTableIfNotExistsAsync(table);
        var read = (await db.GetTableAsync("rls", "copied"))!;
        Assert.Contains(read.ProviderElements, e => e is DmPostgreSqlPolicy);
        await db.DropTableIfExistsAsync("rls", "copied");
        await pg.DropRoleIfExistsAsync("dm_gone");

        // PostgreSQL refuses the policy, and the table goes with it
        await Assert.ThrowsAnyAsync<System.Data.Common.DbException>(() => db.CreateTableIfNotExistsAsync(read));
        Assert.False(await db.DoesTableExistAsync("rls", "copied"));

        read.ProviderElements.Clear();
        Assert.True(await db.CreateTableIfNotExistsAsync(read));
    }

    /// <summary>
    /// The model of the design document, used the way an application does: a function for the session value, a grant, a
    /// policy, and then only the organization's own rows as the application role.
    /// </summary>
    [Fact]
    public async Task The_application_role_sees_and_writes_only_its_own_rows_Async()
    {
        using var db = await OpenPolicyDatabaseAsync();
        var result = await PolicyMigrator().AddTable<PolicyProject>().MigrateAsync(db);
        var changes = Assert.Single(result.Tables).Reconciliation!.ProviderElementChanges;
        Assert.Equal(["row-level security", "policy", "grant"], changes.Select(c => c.Kind));
        Assert.All(changes, c => Assert.Equal(DmProviderElementChangeType.Created, c.ChangeType));

        await db.ExecuteAsync(
            "INSERT INTO rls.policy_projects (organization_id, title) VALUES (@Org1, 'one'), (@Org2, 'two')",
            new { Org1, Org2 }
        );

        await db.ExecuteAsync("SET ROLE dm_app");
        Assert.Empty(await db.QueryAsync<string>("SELECT title FROM rls.policy_projects"));

        await SetOrgAsync(db, Org1);
        Assert.Equal("one", Assert.Single(await db.QueryAsync<string>("SELECT title FROM rls.policy_projects")));

        // The key is a serial, so this also needs the sequence
        await db.ExecuteAsync("INSERT INTO rls.policy_projects (organization_id, title) VALUES (@Org1, 'mine')", new { Org1 });
        var refused = await Assert.ThrowsAsync<PostgresException>(() =>
            db.ExecuteAsync("INSERT INTO rls.policy_projects (organization_id, title) VALUES (@Org2, 'theirs')", new { Org2 })
        );
        Assert.Equal("42501", refused.SqlState);
        Assert.Equal(0, await db.ExecuteAsync("UPDATE rls.policy_projects SET title = 'x' WHERE title = 'two'"));
        Assert.Equal(0, await db.ExecuteAsync("DELETE FROM rls.policy_projects WHERE title = 'two'"));

        // What a reused connection has for a value that was not set
        await db.ExecuteAsync("SELECT set_config('app.organization_id', '', false)");
        Assert.Empty(await db.QueryAsync<string>("SELECT title FROM rls.policy_projects"));
        await db.ExecuteAsync("RESET ROLE");

        // The class can be used without the migrator too: no table without its policies
        await db.ExecuteAsync("DROP TABLE rls.policy_projects");
        Assert.True(await db.CreateTableIfNotExistsAsync<PolicyProject>());
        Assert.True(await db.PostgreSql().DoesPolicyExistAsync<PolicyProject>("org_member"));
        await db.ExecuteAsync("DROP TABLE rls.policy_projects");
        var reconciled = await db.ReconcileTableAsync<PolicyProject>();
        Assert.True(reconciled.TableCreated);
        Assert.Equal(3, reconciled.ProviderElementChanges.Count);
        Assert.False((await db.ReconcileTableAsync<PolicyProject>()).Changed);
    }

    [Fact]
    public async Task A_policy_that_differs_is_changed_back_to_the_model_Async()
    {
        using var db = await OpenPolicyDatabaseAsync();
        var pg = db.PostgreSql();
        DmTable Model(DmPostgreSqlPolicy policy) => Guide("changing", policy);
        var v1 = Model(new DmPostgreSqlPolicy("p", Org, Org));
        await PolicyMigrator(v1).MigrateAsync(db);

        async Task ExpectAsync(DmPostgreSqlPolicy policy, string difference)
        {
            // Not asked to change anything, reconciliation only reports it
            var reported = await db.ReconcileTableAsync(Model(policy));
            Assert.False(reported.Changed);
            Assert.Contains(difference, Assert.Single(reported.Drift).Description, StringComparison.Ordinal);

            var migrated = await PolicyMigrator(Model(policy)).MigrateAsync(db, force: true);
            var change = Assert.Single(migrated.Tables[0].Reconciliation!.ProviderElementChanges);
            Assert.Equal(DmProviderElementChangeType.Changed, change.ChangeType);
            Assert.Contains(difference, change.Description, StringComparison.Ordinal);
            var stored = Assert.Single(await pg.GetPoliciesAsync("rls", "changing"));
            Assert.Equal(policy.Command, stored.Command);
            Assert.Equal(policy.IsRestrictive, stored.IsRestrictive);
            Assert.Equal(policy.Roles, stored.Roles);
            Assert.Equal(policy.Using is null, stored.Using is null);
            Assert.Equal(policy.WithCheck is null, stored.WithCheck is null);
            Assert.False((await db.GetTableReconciliationPlanAsync(Model(policy), applySafeAlterations: true)).HasChanges);
        }

        await ExpectAsync(new DmPostgreSqlPolicy("p", Org, $"{Org} AND title <> 'x;('"), "WITH CHECK");
        await ExpectAsync(new DmPostgreSqlPolicy("p", Org), "WITH CHECK");
        await ExpectAsync(new DmPostgreSqlPolicy("p", Org, roles: ["dm_app", "service"]), "roles");
        await ExpectAsync(new DmPostgreSqlPolicy("p", Org, roles: ["dm_app", "service"], isRestrictive: true), "restrictive");
        await ExpectAsync(new DmPostgreSqlPolicy("p", Org, command: DmPostgreSqlPolicyCommand.Select), "command");

        // Changed by hand
        await db.ExecuteAsync("ALTER POLICY p ON rls.changing USING (true)");
        await ExpectAsync(new DmPostgreSqlPolicy("p", Org, command: DmPostgreSqlPolicyCommand.Select), "USING");
    }

    [Fact]
    public async Task Undeclared_policies_and_permissions_are_reported_and_kept_Async()
    {
        using var db = await OpenPolicyDatabaseAsync();
        var table = Guide(
            "drifting",
            new DmPostgreSqlPolicy("p", Org),
            new DmPostgreSqlGrant("dm_app", DmPostgreSqlTablePrivileges.Select)
        );
        await PolicyMigrator(table).MigrateAsync(db);
        await db.ExecuteAsync(
            """
            CREATE POLICY "Made by hand" ON rls.drifting USING (true);
            GRANT TRUNCATE ON rls.drifting TO dm_app;
            ALTER TABLE rls.drifting FORCE ROW LEVEL SECURITY;
            """
        );

        var result = (await PolicyMigrator(table).MigrateAsync(db, force: true)).Tables[0].Reconciliation!;
        Assert.False(result.Changed);
        Assert.Equal(["Made by hand", "dm_app", "forced"], result.Drift.Select(d => d.Name).Order(StringComparer.Ordinal));
        Assert.Contains("TRUNCATE", result.Drift.Single(d => d.Name == "dm_app").Description, StringComparison.Ordinal);

        // Also when the model has no PostgreSQL elements at all any more
        var bare = await db.GetTableReconciliationPlanAsync(Guide("drifting"));
        Assert.Equal(["Made by hand", "p"], bare.Drift.Select(d => d.Name).Order(StringComparer.Ordinal));

        // It can be dropped by the name it has
        table.ProviderElements.Add(new DmPostgreSqlDroppedPolicy("Made by hand"));
        Assert.False((await db.ReconcileTableAsync(table)).Changed);
        var dropped = Assert.Single((await db.ReconcileTableAsync(table, applyDrops: true)).ProviderElementChanges);
        Assert.Equal(DmProviderElementChangeType.Dropped, dropped.ChangeType);
        Assert.Equal(["p"], await db.PostgreSql().GetPolicyNamesAsync("rls", "drifting"));

        // Row-level security that was turned off is turned on again
        await db.ExecuteAsync("ALTER TABLE rls.drifting DISABLE ROW LEVEL SECURITY");
        Assert.Equal("enabled", Assert.Single((await db.ReconcileTableAsync(table)).ProviderElementChanges).Name);

        // It stays on after the last policy is dropped, and that is reported
        var closed = Guide("drifting", new DmPostgreSqlDroppedPolicy("p"));
        await db.ReconcileTableAsync(closed, applyDrops: true);
        Assert.True((await db.PostgreSql().GetRowSecurityAsync("rls", "drifting")).IsEnabled);
        Assert.Contains((await db.GetTableReconciliationPlanAsync(closed)).Drift, d => d.Name == "enabled");
    }

    [Fact]
    public async Task A_declared_rename_renames_the_policy_Async()
    {
        using var db = await OpenPolicyDatabaseAsync();
        await PolicyMigrator(Guide("renaming", new DmPostgreSqlPolicy("old_name", Org))).MigrateAsync(db);

        var v2 = Guide("renaming", new DmPostgreSqlPolicy("new_name", User, previousNames: ["older_name", "old_name"]));
        var plan = await db.GetTableReconciliationPlanAsync(v2, applySafeAlterations: true);
        var result = (await PolicyMigrator(v2).MigrateAsync(db)).Tables[0].Reconciliation!;
        DmProviderElementChangeType[] expected = [DmProviderElementChangeType.Renamed, DmProviderElementChangeType.Changed];
        Assert.Equal(expected, plan.ProviderElementChanges.Select(c => c.ChangeType));
        Assert.Equal(expected, result.ProviderElementChanges.Select(c => c.ChangeType));
        Assert.Contains("user_id", Assert.Single(await db.PostgreSql().GetPoliciesAsync("rls", "renaming")).Using, StringComparison.Ordinal);
    }

    /// <summary>
    /// PostgreSQL refuses to change or drop a column that a policy uses. A declared policy steps aside; one that nothing
    /// would create again does not.
    /// </summary>
    [Fact]
    public async Task Columns_that_policies_use_can_be_changed_and_dropped_Async()
    {
        using var db = await OpenPolicyDatabaseAsync();
        DmTable Model(int length, params DmProviderElement[] elements)
        {
            var table = Guide("columns", elements);
            table.Columns.Single(c => c.ColumnName == "title").Length = length;
            return table;
        }

        await PolicyMigrator(
                Model(50, new DmPostgreSqlPolicy("titled", "title <> 'x'"), new DmPostgreSqlPolicy("posted", "is_posted"))
            )
            .MigrateAsync(db);

        var wider = Model(80, new DmPostgreSqlPolicy("titled", "title <> 'x'"), new DmPostgreSqlPolicy("posted", "is_posted"));
        var result = (await PolicyMigrator(wider).MigrateAsync(db)).Tables[0].Reconciliation!;
        Assert.Single(result.Altered);
        var change = Assert.Single(result.ProviderElementChanges);
        Assert.Equal(("titled", DmProviderElementChangeType.Changed), (change.Name, change.ChangeType));

        // Both the policy whose condition changes and the policy that goes away used the column
        var without = Guide("columns", new DmPostgreSqlPolicy("titled", "is_shared"), new DmPostgreSqlDroppedPolicy("posted"));
        without.Columns.RemoveAll(c => c.ColumnName is "title" or "is_posted");
        without.DroppedColumns = ["title", "is_posted"];
        var migrated = await PolicyMigrator(without).MigrateAsync(db);
        Assert.True(migrated.IsComplete);
        result = migrated.Tables[0].Reconciliation!;
        Assert.Equal(2, result.Dropped.Count);
        Assert.Equal(
            [("posted", DmProviderElementChangeType.Dropped), ("titled", DmProviderElementChangeType.Changed)],
            result.ProviderElementChanges.Select(c => (c.Name, c.ChangeType)).Order()
        );

        await db.ExecuteAsync("CREATE POLICY by_hand ON rls.columns USING (is_shared)");
        var blocked = Guide("columns");
        blocked.Columns.RemoveAll(c => c.ColumnName is "title" or "is_posted" or "is_shared");
        blocked.DroppedColumns = ["is_shared"];
        migrated = await PolicyMigrator(blocked).MigrateAsync(db);
        Assert.False(migrated.IsComplete);
        Assert.Contains(migrated.Tables[0].Reconciliation!.Blocked, b => b.Name == "is_shared");
        Assert.Equal(["by_hand", "titled"], await db.PostgreSql().GetPolicyNamesAsync("rls", "columns"));
    }

    [Fact]
    public async Task A_policy_that_cannot_be_created_rolls_everything_back_Async()
    {
        using var db = await OpenPolicyDatabaseAsync();
        var table = Guide("failing", new DmPostgreSqlPolicy("p", Org, roles: ["no_such_role"]));
        var error = await Assert.ThrowsAsync<PostgresException>(() => PolicyMigrator(table).MigrateAsync(db));
        Assert.Equal("42704", error.SqlState);
        Assert.False(await db.DoesTableExistAsync("rls", "failing"));

        await Assert.ThrowsAsync<PostgresException>(() => db.CreateTableIfNotExistsAsync(table));
        Assert.False(await db.DoesTableExistAsync("rls", "failing"));
        await Assert.ThrowsAsync<PostgresException>(() => db.CreateTablesIfNotExistsAsync([Guide("fine"), table]));
        Assert.False(await db.DoesTableExistAsync("rls", "fine"));

        // The same when the policy exists and only its role changes
        await PolicyMigrator(Guide("failing", new DmPostgreSqlPolicy("p", Org))).MigrateAsync(db);
        await Assert.ThrowsAsync<PostgresException>(() => PolicyMigrator(table).MigrateAsync(db));
        Assert.Empty(Assert.Single(await db.PostgreSql().GetPoliciesAsync("rls", "failing")).Roles);
    }

    [Fact]
    public async Task An_older_model_does_not_restore_an_old_policy_Async()
    {
        using var db = await OpenPolicyDatabaseAsync();
        var v1 = Guide("rolling", new DmPostgreSqlPolicy("p", "true"));
        var v2 = Guide("rolling", new DmPostgreSqlPolicy("p", Org));
        await PolicyMigrator(v1).MigrateAsync(db);
        await PolicyMigrator(v2).MigrateAsync(db);

        var old = Assert.Single((await PolicyMigrator(v1).MigrateAsync(db)).Tables);
        Assert.Equal(DmTableMigrationOutcome.Superseded, old.Outcome);
        Assert.Contains("rls.current_org_id()", (await db.PostgreSql().GetPoliciesAsync("rls", "rolling"))[0].Using, StringComparison.Ordinal);

        await PolicyMigrator(v1).MigrateAsync(db, force: true);
        Assert.Equal("true", (await db.PostgreSql().GetPoliciesAsync("rls", "rolling"))[0].Using);
    }

    /// <summary>
    /// The first model never completed, so nothing is recorded for it, but it is still an older model.
    /// </summary>
    [Fact]
    public async Task A_first_model_that_stayed_pending_does_not_restore_its_policy_Async()
    {
        using var db = await OpenPolicyDatabaseAsync();
        DmTable Model(string condition, int length)
        {
            var table = Guide("first", new DmPostgreSqlPolicy("p", condition));
            table.Columns.Single(c => c.ColumnName == "title").Length = length;
            return table;
        }

        await db.CreateTableIfNotExistsAsync(Guide("first"));
        await db.ExecuteAsync("CREATE VIEW rls.blocks AS SELECT title FROM rls.first");
        var v1 = Model("true", 80);
        for (var run = 0; run < 2; run++)
        {
            var pending = Assert.Single((await PolicyMigrator(v1).MigrateAsync(db)).Tables);
            Assert.Equal(DmTableMigrationOutcome.Pending, pending.Outcome);
            Assert.Equal(DmTableStatus.NotRecorded, pending.State.Status);
            Assert.Null(pending.State.RecordedFingerprint);
        }

        Assert.True((await PolicyMigrator(Model(Org, 50)).MigrateAsync(db)).IsComplete);
        Assert.Equal(DmTableMigrationOutcome.Superseded, (await PolicyMigrator(v1).MigrateAsync(db)).Tables[0].Outcome);
    }

    /// <summary>
    /// Without permission to drop policies, one that is declared as dropped keeps protecting the table.
    /// </summary>
    [Fact]
    public async Task A_column_change_does_not_drop_policies_that_are_not_created_again_Async()
    {
        using var db = await OpenPolicyDatabaseAsync();
        await db.CreateTableIfNotExistsAsync(
            Guide("kept", new DmPostgreSqlPolicy("p", "title <> 'x'"), new DmPostgreSqlPolicy("limit_rows", "title <> 'y'", isRestrictive: true))
        );
        var wider = Guide("kept", new DmPostgreSqlPolicy("p", "title <> 'x'"), new DmPostgreSqlDroppedPolicy("limit_rows"));
        wider.Columns.Single(c => c.ColumnName == "title").Length = 80;

        var result = await db.ReconcileTableAsync(wider, applySafeAlterations: true);
        Assert.Contains(result.Blocked, b => b.Name == "title");
        Assert.Equal(["limit_rows", "p"], await db.PostgreSql().GetPolicyNamesAsync("rls", "kept"));

        result = await db.ReconcileTableAsync(wider, applySafeAlterations: true, applyDrops: true);
        Assert.Empty(result.Blocked);
        Assert.Equal(["p"], await db.PostgreSql().GetPolicyNamesAsync("rls", "kept"));

        // Two previous names: nothing is renamed, and nothing fails either
        await db.CreateTableIfNotExistsAsync(Guide("kept2"));
        var ambiguous = Guide("kept3", new DmPostgreSqlPolicy("p", "true"));
        ambiguous.PreviousNames = ["kept", "kept2"];
        Assert.Contains((await db.ReconcileTableAsync(ambiguous)).Blocked, b => b.ElementType == DmSchemaElementType.Table);
    }

    [Fact]
    public async Task Each_tenant_schema_gets_policies_that_name_its_own_tables_Async()
    {
        using var db = await OpenPolicyDatabaseAsync();
        await db.ExecuteAsync("DROP SCHEMA IF EXISTS rls_a CASCADE; DROP SCHEMA IF EXISTS rls_b CASCADE");
        const string order = "EXISTS (SELECT 1 FROM {schema}.orders o WHERE o.id = order_lines.order_id)";
        var lines = Guide("order_lines", new DmPostgreSqlPolicy("through_order", order));
        var orders = Guide("orders", new DmPostgreSqlPolicy("org_member", Org));
        lines.SchemaName = orders.SchemaName = null;

        var result = await PolicyMigrator(lines, orders)
            .MigrateSchemasAsync(() => new NpgsqlConnection(fixture.ConnectionString), ["rls_a", "rls_b"], 2);
        Assert.Empty(result.Failed);
        foreach (var schema in new[] { "rls_a", "rls_b" })
        {
            var policy = Assert.Single(await db.PostgreSql().GetPoliciesAsync(schema, "order_lines"));
            Assert.Contains($"{schema}.orders", policy.Using, StringComparison.Ordinal);
        }
    }

    [Fact]
    public async Task Policy_methods_work_one_by_one_Async()
    {
        using var db = await OpenPolicyDatabaseAsync();
        await db.CreateTableIfNotExistsAsync(Guide("methods"));
        var pg = db.PostgreSql();

        var policy = new DmPostgreSqlPolicy("Org_Member", Org);
        Assert.True(await pg.CreatePolicyIfNotExistsAsync("rls", "methods", policy));
        Assert.False(await pg.CreatePolicyIfNotExistsAsync("rls", "methods", policy));
        Assert.Equal((true, false), await pg.GetRowSecurityAsync("rls", "methods"));
        Assert.True(await pg.DoesPolicyExistAsync("rls", "methods", "Org_Member"));
        Assert.True(await pg.AlterPolicyIfExistsAsync("rls", "methods", new DmPostgreSqlPolicy("Org_Member", null, Org, DmPostgreSqlPolicyCommand.Insert)));
        Assert.Equal(DmPostgreSqlPolicyCommand.Insert, Assert.Single(await pg.GetPoliciesAsync("rls", "methods", "org*")).Command);
        Assert.Empty(await pg.GetPoliciesAsync("rls", "methods", "other*"));
        Assert.True(await pg.RenamePolicyIfExistsAsync("rls", "methods", "Org_Member", "renamed"));
        Assert.False(await pg.RenamePolicyIfExistsAsync("rls", "methods", "Org_Member", "renamed"));
        Assert.True(await pg.DropPolicyIfExistsAsync("rls", "methods", "renamed"));
        Assert.False(await pg.DropPolicyIfExistsAsync("rls", "methods", "renamed"));

        Assert.True(await pg.SetRowSecurityAsync("rls", "methods", isEnabled: true, isForced: true));
        Assert.False(await pg.SetRowSecurityAsync("rls", "methods", isEnabled: true, isForced: true));
        Assert.Equal((true, true), await pg.GetRowSecurityAsync("rls", "methods"));

        // Without isForced, it stays as it is
        Assert.False(await pg.SetRowSecurityAsync("rls", "methods", isEnabled: true));
        Assert.Equal((true, true), await pg.GetRowSecurityAsync("rls", "methods"));
        Assert.True(await pg.SetRowSecurityAsync("rls", "methods", isEnabled: true, isForced: false));
        Assert.Equal((true, false), await pg.GetRowSecurityAsync("rls", "methods"));
        await Assert.ThrowsAsync<InvalidOperationException>(() => pg.GetRowSecurityAsync("rls", "no_such_table"));

        const DmPostgreSqlTablePrivileges readAndAdd = DmPostgreSqlTablePrivileges.Select | DmPostgreSqlTablePrivileges.Insert;
        Assert.True(await pg.GrantAsync("rls", "methods", "dm_app", readAndAdd));
        Assert.False(await pg.GrantAsync("rls", "methods", "dm_app", readAndAdd));
        Assert.True(await pg.RevokeAsync("rls", "methods", "dm_app", DmPostgreSqlTablePrivileges.Insert));
        Assert.False(await pg.RevokeAsync("rls", "methods", "dm_app", DmPostgreSqlTablePrivileges.Insert));
        Assert.True(await pg.GrantAsync("rls", "methods", "public", DmPostgreSqlTablePrivileges.Select));
        Assert.False(await pg.GrantAsync("rls", "methods", "PUBLIC", DmPostgreSqlTablePrivileges.Select));

        // A view that applies the policies to whoever queries it
        await pg.CreatePolicyIfNotExistsAsync("rls", "methods", policy);
        await db.ExecuteAsync("INSERT INTO rls.methods (id, organization_id) VALUES (1, @Org1), (2, @Org2)", new { Org1, Org2 });
        Assert.True(await pg.CreateSecurityInvokerViewIfNotExistsAsync("rls", "methods_view", "SELECT id FROM rls.methods"));
        Assert.False(await pg.CreateSecurityInvokerViewIfNotExistsAsync("rls", "methods_view", "SELECT id FROM rls.methods"));
        await db.ExecuteAsync("GRANT SELECT ON rls.methods_view TO dm_app; SET ROLE dm_app");
        await SetOrgAsync(db, Org2);
        Assert.Equal([2], await db.QueryAsync<int>("SELECT id FROM rls.methods_view"));
    }

    [Fact]
    public async Task Policies_grants_and_views_have_the_standard_methods_Async()
    {
        using var db = await OpenPolicyDatabaseAsync();
        var pg = db.PostgreSql();
        await db.CreateTableIfNotExistsAsync<PolicyProject>();

        // By name and condition, without a model of the policy
        Assert.Null(await pg.GetPolicyAsync<PolicyProject>("own"));
        Assert.True(await pg.CreatePolicyIfNotExistsAsync<PolicyProject>("own", Org, command: DmPostgreSqlPolicyCommand.Select, roles: ["dm_app"]));
        Assert.False(await pg.CreatePolicyIfNotExistsAsync<PolicyProject>("own", Org));
        var policy = await pg.GetPolicyAsync(typeof(PolicyProject), "own");
        Assert.Equal((DmPostgreSqlPolicyCommand.Select, "dm_app"), (policy!.Command, Assert.Single(policy.Roles)));

        var grant = await pg.GetGrantAsync<PolicyProject>("dm_app");
        Assert.Equal(DmPostgreSqlTablePrivileges.ReadWrite, grant!.Privileges);
        Assert.True(await pg.DoesGrantExistAsync<PolicyProject>("dm_app", DmPostgreSqlTablePrivileges.Update));
        await pg.RevokeAsync<PolicyProject>("dm_app", DmPostgreSqlTablePrivileges.Update);
        Assert.False(await pg.DoesGrantExistAsync<PolicyProject>("dm_app", DmPostgreSqlTablePrivileges.ReadWrite));
        Assert.Null(await pg.GetGrantAsync<PolicyProject>("public"));
        await pg.GrantAsync<PolicyProject>("PUBLIC", DmPostgreSqlTablePrivileges.Select);
        Assert.Contains(await pg.GetGrantsAsync<PolicyProject>(), g => g.Role == "PUBLIC");

        // An update or a rename does not turn it into a view that shows every row
        await pg.CreateSecurityInvokerViewIfNotExistsAsync("rls", "safe_view", "SELECT id FROM rls.policy_projects");
        await db.ExecuteAsync(
            """
            ALTER VIEW rls.safe_view SET (security_barrier = true);
            GRANT SELECT ON rls.safe_view TO dm_app WITH GRANT OPTION;
            GRANT SELECT ON rls.safe_view TO PUBLIC
            """
        );
        Assert.True(await db.UpdateViewIfExistsAsync("rls", "safe_view", "SELECT id, title FROM rls.policy_projects"));
        Assert.True(await db.RenameViewIfExistsAsync("rls", "safe_view", "safer_view"));
        Assert.True(await pg.IsSecurityInvokerViewAsync("rls", "safer_view"));
        Assert.Equal(
            ("security_barrier=true,security_invoker=true", true, true),
            await db.QuerySingleAsync<(string, bool, bool)>(
                """
                SELECT (SELECT string_agg(o, ',' ORDER BY o) FROM unnest(reloptions) o),
                    has_table_privilege('dm_app', oid, 'SELECT WITH GRANT OPTION'), has_table_privilege('service', oid, 'SELECT')
                FROM pg_class WHERE oid = 'rls.safer_view'::regclass
                """
            )
        );
        Assert.Contains("title", (await db.GetViewAsync("rls", "safer_view"))!.Definition, StringComparison.Ordinal);
        Assert.True(await pg.SetSecurityInvokerIfViewExistsAsync("rls", "safer_view", isSecurityInvoker: false));
        Assert.False(await pg.IsSecurityInvokerViewAsync("rls", "safer_view"));
        Assert.True(await db.UpdateViewIfExistsAsync("rls", "safer_view", "SELECT id FROM rls.policy_projects"));
        Assert.False(await pg.IsSecurityInvokerViewAsync("rls", "safer_view"));
        Assert.False(await pg.SetSecurityInvokerIfViewExistsAsync("rls", "no_view", isSecurityInvoker: true));
    }

    [Fact]
    public async Task Session_value_functions_have_the_standard_methods_Async()
    {
        using var db = await OpenPolicyDatabaseAsync();
        var pg = db.PostgreSql();
        await db.ExecuteAsync(
            """
            CREATE FUNCTION rls.other() RETURNS int LANGUAGE sql AS 'SELECT 1';
            CREATE FUNCTION rls.zone() RETURNS text LANGUAGE sql AS $$ SELECT current_setting('TimeZone') $$;
            CREATE FUNCTION rls.by_hand() RETURNS uuid LANGUAGE sql STABLE AS
            $$ SELECT NULLIF(current_setting('app.by_hand', true), '')::uuid $$
            """
        );
        Assert.Equal("app.by_hand", (await pg.GetSessionValueFunctionAsync("rls", "by_hand"))!.SessionValueName);
        Assert.True(await pg.DropSessionValueFunctionIfExistsAsync("rls", "by_hand"));

        // Another function with the name is left alone, and is no error
        Assert.False(await pg.CreateSessionValueFunctionIfNotExistsAsync("rls", "other", "app.other", typeof(int)));

        Assert.Equal(["current_org_id", "current_org_ids", "current_user_id"], await pg.GetSessionValueFunctionNamesAsync("rls"));
        Assert.Equal(2, (await pg.GetSessionValueFunctionsAsync("rls", "current_org*")).Count);
        var function = await pg.GetSessionValueFunctionAsync("rls", "current_org_ids");
        Assert.Equal(("app.organization_ids", "uuid[]"), (function!.SessionValueName, function.SqlType));
        var copy = new DmPostgreSqlSessionValueFunction("rls", "copy_of_ids", function.SessionValueName, function.SqlType);
        Assert.True(await pg.CreateSessionValueFunctionIfNotExistsAsync(copy));
        Assert.True(await pg.DropSessionValueFunctionIfExistsAsync("rls", "copy_of_ids"));
        var wrong = new DmPostgreSqlSessionValueFunction("rls", "wrong", "app.x", "uuid AS 'x'");
        await Assert.ThrowsAsync<ArgumentException>(() => pg.CreateSessionValueFunctionIfNotExistsAsync(wrong));
        Assert.False(await pg.DoesSessionValueFunctionExistAsync("rls", "other"));
        Assert.False(await pg.DropSessionValueFunctionIfExistsAsync("rls", "other"));

        Assert.True(await pg.RenameSessionValueFunctionIfExistsAsync("rls", "current_org_ids", "my_org_ids"));
        Assert.False(await pg.RenameSessionValueFunctionIfExistsAsync("rls", "current_org_ids", "my_org_ids"));
        Assert.True(await pg.DropSessionValueFunctionIfExistsAsync("rls", "my_org_ids"));
        Assert.False(await pg.DoesSessionValueFunctionExistAsync("rls", "my_org_ids"));
    }

    [Fact]
    public async Task Roles_have_the_standard_methods_Async()
    {
        using var db = await OpenPolicyDatabaseAsync();
        var pg = db.PostgreSql();
        await db.ExecuteAsync("""DROP ROLE IF EXISTS "Dm Login"; DROP ROLE IF EXISTS dm_renamed""");
        const string password = "it's a pässword";

        Assert.False(await pg.DoesRoleExistAsync("Dm Login"));
        Assert.True(await pg.CreateRoleIfNotExistsAsync("Dm Login", canLogin: true, password: password));
        Assert.False(await pg.CreateRoleIfNotExistsAsync(new DmPostgreSqlRole("Dm Login")));
        Assert.False(await pg.DoesRoleExistAsync("dm login"));
        Assert.Contains("Dm Login", await pg.GetRoleNamesAsync("dm*"));
        Assert.DoesNotContain(await pg.GetRoleNamesAsync(), r => r.StartsWith("pg_", StringComparison.Ordinal));
        var role = await pg.GetRoleAsync("Dm Login");
        Assert.True(role is { CanLogin: true, BypassesRowSecurity: false, IsSuperuser: false, Password: null });

        async Task<string?> LogInAsync(string name)
        {
            var settings = new NpgsqlConnectionStringBuilder(fixture.ConnectionString) { Username = name, Password = password, Pooling = false };
            using var login = new NpgsqlConnection(settings.ConnectionString);
            return await login.ExecuteScalarAsync<string>("SELECT current_user::text");
        }

        Assert.Equal("Dm Login", await LogInAsync("Dm Login"));

        // Without a password, the role keeps the one it has
        Assert.True(await pg.AlterRoleIfExistsAsync(new DmPostgreSqlRole("Dm Login", canLogin: true, bypassesRowSecurity: true)));
        Assert.True((await pg.GetRoleAsync("Dm Login"))!.BypassesRowSecurity);
        Assert.True(await pg.RenameRoleIfExistsAsync("Dm Login", "dm_renamed"));
        Assert.Equal("dm_renamed", await LogInAsync("dm_renamed"));
        Assert.False(await pg.AlterRoleIfExistsAsync(new DmPostgreSqlRole("Dm Login")));
        Assert.False(await pg.RenameRoleIfExistsAsync("Dm Login", "x"));

        // PostgreSQL does not drop a role that still has permissions
        await db.CreateTableIfNotExistsAsync(Guide("granted", new DmPostgreSqlGrant("dm_renamed", DmPostgreSqlTablePrivileges.ReadWrite)));
        await Assert.ThrowsAsync<PostgresException>(() => pg.DropRoleIfExistsAsync("dm_renamed"));
        Assert.True(await pg.RevokeAllInSchemaAsync("rls", "dm_renamed"));
        Assert.True(await pg.DropRoleIfExistsAsync("dm_renamed"));
        Assert.False(await pg.DropRoleIfExistsAsync("dm_renamed"));
        Assert.False(await pg.RevokeAllInSchemaAsync("rls", "dm_renamed"));
        Assert.Throws<ArgumentException>(() => new DmPostgreSqlRole("public"));
        Assert.Throws<ArgumentException>(() => new DmPostgreSqlRole("x", password: "soft\u00ADhyphen"));

        // Names that are not allowed here can still exist
        await db.ExecuteAsync("""CREATE ROLE "PUBLIC" """);
        Assert.True(await pg.DoesRoleExistAsync("PUBLIC"));
        Assert.True(await pg.DropRoleIfExistsAsync("PUBLIC"));
    }

    [Fact]
    public async Task Role_members_get_the_permissions_of_the_role_Async()
    {
        using var db = await OpenPolicyDatabaseAsync();
        var pg = db.PostgreSql();
        await db.ExecuteAsync("""DROP ROLE IF EXISTS "Dm Readers"; DROP ROLE IF EXISTS "Dm Member" """);
        await pg.CreateRoleIfNotExistsAsync("Dm Readers");
        await pg.CreateRoleIfNotExistsAsync("Dm Member");

        Assert.False(await pg.DoesRoleMemberExistAsync("Dm Readers", "Dm Member"));
        Assert.True(await pg.AddRoleMemberIfNotExistsAsync("Dm Readers", "Dm Member"));
        Assert.False(await pg.AddRoleMemberIfNotExistsAsync("Dm Readers", "Dm Member"));
        Assert.True(await pg.DoesRoleMemberExistAsync("Dm Readers", "Dm Member"));
        Assert.False(await pg.DoesRoleMemberExistAsync("Dm Member", "Dm Readers"));
        Assert.Contains("Dm Member", await pg.GetRoleMemberNamesAsync("Dm Readers"));

        await db.CreateTableIfNotExistsAsync(Guide("readable", new DmPostgreSqlGrant("Dm Readers", DmPostgreSqlTablePrivileges.Select)));
        Task<bool> CanReadAsync() => db.ExecuteScalarAsync<bool>("SELECT has_table_privilege('Dm Member', 'rls.readable', 'SELECT')");
        Assert.True(await CanReadAsync());

        Assert.True(await pg.RemoveRoleMemberIfExistsAsync("Dm Readers", "Dm Member"));
        Assert.False(await pg.RemoveRoleMemberIfExistsAsync("Dm Readers", "Dm Member"));
        Assert.False(await CanReadAsync());

        // Another role granted it, which PostgreSQL 16 and later keep apart
        await db.ExecuteAsync("""DROP ROLE IF EXISTS "Dm Granter"; CREATE ROLE "Dm Granter" CREATEROLE""");
        await db.ExecuteAsync("""GRANT "Dm Readers" TO "Dm Granter" WITH ADMIN OPTION""");
        await db.ExecuteAsync("""SET ROLE "Dm Granter"; GRANT "Dm Readers" TO "Dm Member"; RESET ROLE""");
        Assert.True(await pg.RemoveRoleMemberIfExistsAsync("Dm Readers", "Dm Member"));
        Assert.False(await pg.DoesRoleMemberExistAsync("Dm Readers", "Dm Member"));
        Assert.True(await pg.DropRoleIfExistsAsync("Dm Granter"));

        await pg.RevokeAllInSchemaAsync("rls", "Dm Readers");
        Assert.True(await pg.DropRoleIfExistsAsync("Dm Readers"));
        Assert.True(await pg.DropRoleIfExistsAsync("Dm Member"));
    }

    [Fact]
    public async Task Policies_step_aside_for_a_collation_Async()
    {
        using var db = await OpenPolicyDatabaseAsync();
        const string collation = "C";
        static DmTable Members(bool withCollation)
        {
            var table = Guide("members", new DmPostgreSqlPolicy("admins", "role = 'admin'"));
            if (withCollation)
            {
                table.Columns.Single(c => c.ColumnName == "role").SetCollation(DbProviderType.PostgreSql, collation);
            }

            return table;
        }

        Assert.True((await PolicyMigrator(Members(false)).MigrateAsync(db)).IsComplete);

        // The migrator without the setting reports it, and leaves the policy alone
        var model = Members(true);
        Assert.Contains((await db.GetTableReconciliationPlanAsync(model)).Drift, d => d.Name == "role");
        var result = await db.ReconcileTableAsync(model, updateCollations: true);
        Assert.Empty(result.Blocked);
        Assert.Single(result.UpdatedCollations);
        Assert.Equal(["admins"], await db.PostgreSql().GetPolicyNamesAsync("rls", "members"));
        Assert.Equal(collation, (await db.GetColumnAsync("rls", "members", "role"))!.GetCollation(DbProviderType.PostgreSql));
    }

    /// <summary>
    /// The policy of one table reads a column of another. It steps aside too, whether or not its own model changes.
    /// </summary>
    [Fact]
    public async Task Policies_of_other_tables_do_not_block_a_column_change_Async()
    {
        using var db = await OpenPolicyDatabaseAsync();
        const string admin = "EXISTS (SELECT 1 FROM {schema}.members m WHERE m.role = 'admin')";
        static DmTable Members(int length)
        {
            var table = Guide("members");
            table.Columns.Single(c => c.ColumnName == "role").Length = length;
            return table;
        }

        DmTable Papers(params DmProviderElement[] more) =>
            Guide("papers", [new DmPostgreSqlPolicy("admins", admin, isRestrictive: true), .. more]);

        await PolicyMigrator(Members(20), Papers()).MigrateAsync(db);

        // Only "members" changes
        var result = await PolicyMigrator(Members(40), Papers()).MigrateAsync(db);
        Assert.True(result.IsComplete);
        Assert.Single(result.Tables[0].Reconciliation!.Altered);
        Assert.Equal(DmTableMigrationOutcome.Unchanged, result.Tables[1].Outcome);
        var again = Assert.Single(result.Tables[1].Reconciliation!.ProviderElementChanges);
        Assert.Equal(("admins", DmProviderElementChangeType.Changed), (again.Name, again.ChangeType));
        Assert.True(Assert.Single(await db.PostgreSql().GetPoliciesAsync("rls", "papers")).IsRestrictive);

        // Both change
        result = await PolicyMigrator(Members(60), Papers(new DmPostgreSqlPolicy("everyone", "true"))).MigrateAsync(db);
        Assert.True(result.IsComplete);
        Assert.Equal(["admins", "everyone"], await db.PostgreSql().GetPolicyNamesAsync("rls", "papers"));

        // "papers" is blocked, because of two previous names, and still gets its policy back
        await db.CreateTableIfNotExistsAsync(Guide("old_papers"));
        await db.CreateTableIfNotExistsAsync(Guide("older_papers"));
        var blocked = Papers(new DmPostgreSqlPolicy("everyone", "true"));
        blocked.PreviousNames = ["old_papers", "older_papers"];
        await PolicyMigrator(Members(80), blocked).MigrateAsync(db);
        Assert.Equal(["admins", "everyone"], await db.PostgreSql().GetPolicyNamesAsync("rls", "papers"));

        // Without the model of "papers", nothing would create the policy again
        result = await PolicyMigrator(Members(100)).MigrateAsync(db);
        Assert.Contains(result.Tables[0].Reconciliation!.Blocked, b => b.Name == "role");
        Assert.Equal(["admins", "everyone"], await db.PostgreSql().GetPolicyNamesAsync("rls", "papers"));
    }

    /// <summary>
    /// The connection has a transaction, but the call does not get it.
    /// </summary>
    [Fact]
    public async Task A_transaction_that_was_not_passed_is_used_Async()
    {
        using var db = await OpenPolicyDatabaseAsync();
        var model = Guide("ambient", new DmPostgreSqlPolicy("p", "title <> 'x'"));
        var wider = Guide("ambient", new DmPostgreSqlPolicy("p", "title <> 'x'"));
        wider.Columns.Single(c => c.ColumnName == "title").Length = 80;

        using (db.BeginTransaction())
        {
            Assert.True(await db.CreateTableIfNotExistsAsync(model));
            await db.CreateTablesIfNotExistsAsync([Guide("ambient2", new DmPostgreSqlPolicy("p", "true"))]);
            Assert.False((await db.GetTableReconciliationPlanAsync(model)).HasChanges);
            var result = await db.ReconcileTableAsync(wider, applySafeAlterations: true);
            Assert.Single(result.Altered);
            Assert.Equal(["p"], await db.PostgreSql().GetPolicyNamesAsync("rls", "ambient"));
            Assert.True(await db.DoesTableExistAsync("rls", "ambient2"));
        }

        // Rolled back with the transaction that was open
        Assert.False(await db.DoesTableExistAsync("rls", "ambient"));
    }

    [Theory]
    [InlineData("true) WITH CHECK (true")]
    [InlineData("true); DROP TABLE x")]
    [InlineData("true -- comment")]
    [InlineData("(true")]
    [InlineData("title = 'open")]
    [InlineData("title = '\\' OR true) TO x USING (true")]
    [InlineData("title = '\\' || '); DROP TABLE x; --'")]
    [InlineData("title = $$x$$")]
    [InlineData("EXISTS (DELETE FROM t)")]
    public async Task A_condition_that_is_more_than_a_condition_is_refused_Async(string condition)
    {
        using var db = await OpenPolicyDatabaseAsync();
        var table = Guide("refused", new DmPostgreSqlPolicy("p", condition));
        await Assert.ThrowsAsync<ArgumentException>(() => PolicyMigrator(table).MigrateAsync(db));
        Assert.False(await db.DoesTableExistAsync("rls", "refused"));
    }

    [Fact]
    public async Task Contradictory_policies_are_refused_Async()
    {
        using var db = await OpenPolicyDatabaseAsync();
        var p = new DmPostgreSqlPolicy("p", "true");
        DmProviderElement[][] contradictions =
        [
            [p, new DmPostgreSqlPolicy("P", "false")],
            [p, new DmPostgreSqlDroppedPolicy("p")],
            [p, new DmPostgreSqlPolicy("q", "true", previousNames: ["p"])],
            [new DmPostgreSqlPolicy("q", "true", previousNames: ["p"]), new DmPostgreSqlDroppedPolicy("p")],
        ];
        foreach (var elements in contradictions)
        {
            await Assert.ThrowsAsync<InvalidOperationException>(() => PolicyMigrator(Guide("contra", elements)).MigrateAsync(db));
        }
    }

    private async Task<IDbConnection> OpenPolicyDatabaseAsync()
    {
        var db = await OpenConnectionAsync();
        await db.ExecuteAsync("DROP SCHEMA IF EXISTS rls CASCADE; CREATE SCHEMA rls");
        foreach (var role in new[] { "dm_app", "catalog_admin", "service", "reporting" })
        {
            if (await db.ExecuteScalarAsync<int>("SELECT count(*) FROM pg_roles WHERE rolname = @role", new { role }) == 0)
            {
                await db.ExecuteAsync($"CREATE ROLE {role}");
            }
        }

        var pg = db.PostgreSql();
        Assert.True(await pg.CreateSessionValueFunctionIfNotExistsAsync("rls", "current_org_id", "app.organization_id", typeof(Guid)));
        Assert.False(await pg.CreateSessionValueFunctionIfNotExistsAsync("rls", "current_org_id", "app.organization_id", typeof(Guid)));
        await pg.CreateSessionValueFunctionIfNotExistsAsync("rls", "current_user_id", "app.user_id", typeof(Guid));
        await pg.CreateSessionValueFunctionIfNotExistsAsync("rls", "current_org_ids", "app.organization_ids", typeof(Guid[]));
        await db.ExecuteAsync("SELECT set_config('app.organization_ids', @ids, false)", new { ids = $"{Org1},{Org2}" });
        Assert.Equal([Org1, Org2], (await db.ExecuteScalarAsync<Guid[]>("SELECT rls.current_org_ids()"))!);
        return db;
    }

    private static Task SetOrgAsync(IDbConnection db, Guid org) =>
        db.ExecuteAsync("SELECT set_config('app.organization_id', @org, false)", new { org = org.ToString() });

    private static DmMigrator PolicyMigrator(params DmTable[] tables)
    {
        var migrator = new DmMigrator(new DmMigrationOptions { SchemaName = "rls" });
        foreach (var table in tables)
        {
            migrator.AddTable(table);
        }

        return migrator;
    }

    /// <summary>
    /// A table with every column that the policies of the guide use.
    /// </summary>
    private static DmTable Guide(string name, params DmProviderElement[] elements) =>
        new(
            "rls",
            name,
            [
                new DmColumn("rls", name, "id", typeof(int), isPrimaryKey: true),
                new DmColumn("rls", name, "organization_id", typeof(Guid), isNullable: true),
                new DmColumn("rls", name, "user_id", typeof(Guid), isNullable: true),
                new DmColumn("rls", name, "order_id", typeof(int), isNullable: true),
                new DmColumn("rls", name, "role", typeof(string), length: 20, isNullable: true),
                new DmColumn("rls", name, "title", typeof(string), length: 50, isNullable: true),
                new DmColumn("rls", name, "is_published", typeof(bool), isNullable: true),
                new DmColumn("rls", name, "is_posted", typeof(bool), isNullable: true),
                new DmColumn("rls", name, "is_shared", typeof(bool), isNullable: true),
            ]
        )
        {
            ProviderElements = [.. elements],
        };

    [DmTable("rls", "policy_projects")]
    [DmPostgreSqlPolicy("org_member", Using = Org, WithCheck = Org)]
    [DmPostgreSqlGrant("dm_app", DmPostgreSqlTablePrivileges.ReadWrite)]
    public class PolicyProject
    {
        [DmColumn("id", isPrimaryKey: true, isAutoIncrement: true)]
        public int Id { get; set; }

        [DmColumn("organization_id")]
        public Guid OrganizationId { get; set; }

        [DmColumn("title", length: 50)]
        public string Title { get; set; } = string.Empty;
    }
}

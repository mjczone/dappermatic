using System.Data;
using System.Data.Common;
using Dapper;
using MJCZone.DapperMatic.DataAnnotations;
using MJCZone.DapperMatic.Migrations;
using MJCZone.DapperMatic.Models;

namespace MJCZone.DapperMatic.Tests.ProviderDDLTests;

public abstract partial class SqlServerDatabaseMethodsTests<TDatabaseFixture>
{
    private const string Org = "organization_id = CAST(SESSION_CONTEXT(N'app.organization_id') AS uniqueidentifier)";
    private const string User = "user_id = CAST(SESSION_CONTEXT(N'app.user_id') AS uniqueidentifier)";
    private const string Never = "1 = 0";

    private static readonly Guid Org1 = Guid.Parse("11111111-1111-1111-1111-111111111111");
    private static readonly Guid Org2 = Guid.Parse("22222222-2222-2222-2222-222222222222");

    /// <summary>
    /// Every policy of docs/guide/row-level-security.md, as a model. They are all created, and a second look finds nothing
    /// to change.
    /// </summary>
    [Fact]
    public async Task Every_policy_of_the_guide_is_created_and_compares_as_equal_Async()
    {
        using var db = await OpenPolicyDatabaseAsync();
        const string anyOrg =
            "EXISTS (SELECT 1 FROM STRING_SPLIT(CAST(SESSION_CONTEXT(N'app.organization_ids') AS nvarchar(4000)), N',') AS ids "
            + "WHERE organization_id = CAST(ids.value AS uniqueidentifier))";
        const string ownInOrg = $"{Org} AND {User}";
        const string order = "EXISTS (SELECT 1 FROM {schema}.orders AS o WHERE o.id = order_lines.order_id)";
        const string admin = $"""
            {Org}
            AND EXISTS (
              SELECT 1 FROM {"{schema}"}.memberships AS m
              WHERE m.organization_id = documents.organization_id AND m.role = N'admin'
            )
            """;

        DmTable[] tables =
        [
            Guide("projects", new DmSqlServerPolicy("projects_policy", Org, Org)),
            Guide("audit_events", new DmSqlServerPolicy("audit_policy", Org, blockInsert: Org, blockUpdateBefore: Never, blockDelete: Never)),
            Guide("invoices", new DmSqlServerPolicy("invoices_policy", Org, Never)),
            Guide("templates", new DmSqlServerPolicy("templates_policy", $"{Org} OR organization_id IS NULL", Org)),
            Guide("countries", new DmSqlServerPolicy("countries_policy", block: "IS_ROLEMEMBER(N'catalog_admin') = 1")),
            Guide("user_settings", new DmSqlServerPolicy("user_settings_policy", User, User)),
            Guide("comments", new DmSqlServerPolicy("comments_policy", Org, blockInsert: ownInOrg, blockUpdate: ownInOrg, blockUpdateBefore: ownInOrg, blockDelete: ownInOrg)),
            Guide("job_queue", new DmSqlServerPolicy("job_queue_policy", "IS_ROLEMEMBER(N'service') = 1", "IS_ROLEMEMBER(N'service') = 1")),
            Guide("sites", new DmSqlServerPolicy("sites_policy", anyOrg, anyOrg)),
            Guide("order_lines", new DmSqlServerPolicy("order_lines_policy", order, order)),
            Guide("orders", new DmSqlServerPolicy("orders_policy", Org, Org)),
            Guide("memberships", new DmSqlServerPolicy("memberships_policy", User)),
            Guide("documents", new DmSqlServerPolicy("documents_policy", Org, blockDelete: admin)),
            Guide("articles", new DmSqlServerPolicy("articles_policy", $"is_published = 1 OR {Org}", isEnabled: false)),
            Guide("odd_names", new DmSqlServerPolicy("odd_policy", "[title] <> 'organization_id' AND odd_names.role = N'it''s'")),
        ];

        // "order_lines" comes before "orders", which its policy reads
        var result = await PolicyMigrator(tables).MigrateAsync(db);
        Assert.True(result.IsComplete);

        foreach (var table in tables)
        {
            var policy = table.ProviderElements.OfType<DmSqlServerPolicy>().Single();
            var stored = Assert.Single(await db.SqlServer().GetPoliciesAsync("rls", table.TableName));
            Assert.Equal(policy.Name, stored.Name);
            Assert.Equal(policy.IsEnabled, stored.IsEnabled);
            Assert.Equal(
                policy.GetFacets().Select(f => f.Value?.Replace("{schema}", "[rls]", StringComparison.Ordinal)),
                stored.GetFacets().Select(f => f.Value)
            );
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

    [Fact]
    public async Task The_application_role_sees_and_writes_only_its_own_rows_Async()
    {
        using var db = await OpenPolicyDatabaseAsync();
        var result = await PolicyMigrator().AddTable<PolicyProject>().MigrateAsync(db);
        var changes = Assert.Single(result.Tables).Reconciliation!.ProviderElementChanges;
        Assert.Equal([("policy", "policy_projects_policy"), ("grant", "dm_app")], changes.Select(c => (c.Kind, c.Name)));
        Assert.All(changes, c => Assert.Equal(DmProviderElementChangeType.Created, c.ChangeType));

        // The policy applies to an administrator too
        const string insert = "INSERT INTO rls.policy_projects (organization_id, title) VALUES (@org, @title)";
        await Assert.ThrowsAnyAsync<DbException>(() => db.ExecuteAsync(insert, new { org = Org1, title = "one" }));
        await SetOrgAsync(db, Org1);
        await db.ExecuteAsync(insert, new { org = Org1, title = "one" });
        await SetOrgAsync(db, Org2);
        await db.ExecuteAsync(insert, new { org = Org2, title = "two" });
        await SetOrgAsync(db, null);

        await db.ExecuteAsync("EXECUTE AS USER = 'dm_user'");
        Assert.Empty(await db.QueryAsync<string>("SELECT title FROM rls.policy_projects"));
        await SetOrgAsync(db, Org1);
        Assert.Equal("one", Assert.Single(await db.QueryAsync<string>("SELECT title FROM rls.policy_projects")));
        await db.ExecuteAsync(insert, new { org = Org1, title = "mine" });
        var refused = await Assert.ThrowsAnyAsync<DbException>(() => db.ExecuteAsync(insert, new { org = Org2, title = "theirs" }));
        Assert.Contains("block predicate", refused.Message, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(0, await db.ExecuteAsync("UPDATE rls.policy_projects SET title = 'x' WHERE title = 'two'"));
        Assert.Equal(0, await db.ExecuteAsync("DELETE FROM rls.policy_projects WHERE title = 'two'"));
        await Assert.ThrowsAnyAsync<DbException>(() =>
            db.ExecuteAsync("UPDATE rls.policy_projects SET organization_id = @Org2 WHERE title = 'one'", new { Org2 })
        );
        await db.ExecuteAsync("REVERT");

        // The class can be used without the migrator too: no table without its policy
        Assert.True(await db.DropTableIfExistsAsync<PolicyProject>());
        Assert.Equal(0, await db.ExecuteScalarAsync<int>("SELECT COUNT(*) FROM sys.objects WHERE schema_id = SCHEMA_ID('rls') AND type = 'IF'"));
        Assert.True(await db.CreateTableIfNotExistsAsync<PolicyProject>());
        Assert.True(await db.SqlServer().DoesPolicyExistAsync<PolicyProject>("policy_projects_policy"));
        await db.DropTableIfExistsAsync<PolicyProject>();
        var reconciled = await db.ReconcileTableAsync<PolicyProject>();
        Assert.True(reconciled.TableCreated);
        Assert.Equal(2, reconciled.ProviderElementChanges.Count);
        Assert.False((await db.ReconcileTableAsync<PolicyProject>()).Changed);
    }

    [Fact]
    public async Task A_policy_that_differs_is_changed_back_to_the_model_Async()
    {
        using var db = await OpenPolicyDatabaseAsync();
        DmTable Model(DmSqlServerPolicy policy) => Guide("changing", policy);
        await PolicyMigrator(Model(new DmSqlServerPolicy("p", Org, Org))).MigrateAsync(db);

        async Task ExpectAsync(DmSqlServerPolicy policy, string difference)
        {
            // Not asked to change anything, reconciliation only reports it
            var reported = await db.ReconcileTableAsync(Model(policy));
            Assert.False(reported.Changed);
            Assert.Contains(difference, Assert.Single(reported.Drift).Description, StringComparison.Ordinal);

            var migrated = await PolicyMigrator(Model(policy)).MigrateAsync(db, force: true);
            var change = Assert.Single(migrated.Tables[0].Reconciliation!.ProviderElementChanges);
            Assert.Equal(DmProviderElementChangeType.Changed, change.ChangeType);
            Assert.Contains(difference, change.Description, StringComparison.Ordinal);
            var stored = Assert.Single(await db.SqlServer().GetPoliciesAsync("rls", "changing"));
            Assert.Equal(policy.GetFacets(), stored.GetFacets());
            Assert.False((await db.GetTableReconciliationPlanAsync(Model(policy), applySafeAlterations: true)).HasChanges);
        }

        await ExpectAsync(new DmSqlServerPolicy("p", Org, $"{Org} AND title <> 'x;('"), "BLOCK");
        await ExpectAsync(new DmSqlServerPolicy("p", Org), "BLOCK");
        await ExpectAsync(new DmSqlServerPolicy("p", Org, blockInsert: Org), "BLOCK AFTER INSERT");
        await ExpectAsync(new DmSqlServerPolicy("p", User, blockInsert: Org), "FILTER");
        await ExpectAsync(new DmSqlServerPolicy("p", User, blockInsert: Org, isEnabled: false), "enabled");

        // Changed by hand
        var policy = new DmSqlServerPolicy("p", User, blockInsert: Org);
        await ExpectAsync(policy, "enabled");
        await db.ExecuteAsync("ALTER SECURITY POLICY rls.p WITH (STATE = OFF)");
        await ExpectAsync(policy, "enabled");
        await db.ExecuteAsync("ALTER SECURITY POLICY rls.p ALTER FILTER PREDICATE rls.p_block_insert(organization_id) ON rls.changing");
        await ExpectAsync(policy, "FILTER");
        await db.ExecuteAsync("ALTER SECURITY POLICY rls.p ALTER FILTER PREDICATE rls.p_filter(organization_id) ON rls.changing");
        await ExpectAsync(policy, "FILTER");
    }

    [Fact]
    public async Task Undeclared_policies_and_permissions_are_reported_and_kept_Async()
    {
        using var db = await OpenPolicyDatabaseAsync();
        await ExecuteEachAsync(
            db,
            "CREATE FUNCTION rls.by_hand(@id int) RETURNS TABLE WITH SCHEMABINDING AS RETURN SELECT 1 AS ok WHERE @id > 0"
        );
        var table = Guide("drifting", new DmSqlServerGrant("dm_app", DmSqlServerTablePrivileges.ReadWrite));
        await PolicyMigrator(table).MigrateAsync(db);
        await db.ExecuteAsync(
            """
            CREATE SECURITY POLICY rls.[Made by hand] ADD FILTER PREDICATE rls.by_hand(id) ON rls.drifting;
            GRANT REFERENCES ON rls.drifting TO dm_app;
            DENY DELETE ON rls.drifting TO dm_app;
            """
        );

        var result = (await PolicyMigrator(table).MigrateAsync(db, force: true)).Tables[0].Reconciliation!;
        Assert.False(result.Changed);
        Assert.Equal(["Made by hand", "dm_app", "dm_app"], result.Drift.Select(d => d.Name).Order(StringComparer.Ordinal));
        Assert.Contains(result.Drift, d => d.Description.Contains("REFERENCES", StringComparison.Ordinal));
        Assert.Contains(result.Drift, d => d.Description.Contains("denied DELETE", StringComparison.Ordinal));

        // SQL Server applies one policy to a table. The error says which one is in the way, and nothing changes.
        var second = Guide("drifting", new DmSqlServerPolicy("p", Org));
        var error = await Assert.ThrowsAsync<InvalidOperationException>(() => PolicyMigrator(second).MigrateAsync(db));
        Assert.Contains("Made by hand", error.Message, StringComparison.Ordinal);
        Assert.Equal(["Made by hand"], await db.SqlServer().GetPolicyNamesAsync("rls", "drifting"));

        // It can be dropped by the name it has, and replaced
        second.ProviderElements.Add(new DmSqlServerDroppedPolicy("Made by hand"));
        var replaced = await db.ReconcileTableAsync(second, applyDrops: true);
        Assert.Equal(
            [DmProviderElementChangeType.Dropped, DmProviderElementChangeType.Created],
            replaced.ProviderElementChanges.Select(c => c.ChangeType)
        );
        Assert.Equal(["p"], await db.SqlServer().GetPolicyNamesAsync("rls", "drifting"));

        // The function was not created here, so it is still there
        Assert.Equal(1, await db.ExecuteScalarAsync<int>("SELECT COUNT(*) FROM sys.objects WHERE name = 'by_hand'"));
    }

    [Fact]
    public async Task What_was_not_created_by_dappermatic_is_read_back_too_Async()
    {
        using var db = await OpenPolicyDatabaseAsync();
        await ExecuteEachAsync(
            db,
            "CREATE FUNCTION rls.by_hand(@id int) RETURNS TABLE WITH SCHEMABINDING AS RETURN SELECT 1 AS ok WHERE @id > 1"
        );
        await PolicyMigrator(Guide("foreign_policy", new DmSqlServerGrant("dm_app", DmSqlServerTablePrivileges.ReadWrite)))
            .MigrateAsync(db);
        await db.ExecuteAsync("CREATE SECURITY POLICY rls.made_by_hand ADD FILTER PREDICATE rls.by_hand(id) ON rls.foreign_policy");

        var read = (await db.GetTableAsync("rls", "foreign_policy"))!;
        Assert.Equal(["dm_app", "made_by_hand"], read.ProviderElements.Select(e => e.Name).Order(StringComparer.Ordinal));
        var plan = await db.GetTableReconciliationPlanAsync(read, applySafeAlterations: true, applyDrops: true);
        Assert.False(plan.HasChanges, string.Join("; ", plan.ProviderElementChanges));
        Assert.Empty(plan.Drift);

        await db.DropTableIfExistsAsync("rls", "foreign_policy");
        Assert.True(await db.CreateTableIfNotExistsAsync(read));
        await db.ExecuteAsync("INSERT INTO rls.foreign_policy (id) VALUES (1), (2)");
        Assert.Equal(2, await db.ExecuteScalarAsync<int>("SELECT MAX(id) * COUNT(*) FROM rls.foreign_policy"));
        Assert.False((await db.ReconcileTableAsync(read, applySafeAlterations: true)).Changed);
        await db.DropTableIfExistsAsync("rls", "foreign_policy");
    }

    [Fact]
    public async Task A_nonclustered_primary_key_survives_a_round_trip_Async()
    {
        using var db = await OpenPolicyDatabaseAsync();
        var onColumn = Guide("heap", new DmSqlServerNonclusteredPrimaryKey());
        var named = Guide("heap_too", new DmSqlServerNonclusteredPrimaryKey());
        named.Columns[0].IsPrimaryKey = false;
        named.PrimaryKeyConstraint = new DmPrimaryKeyConstraint("pk_two", [new("id"), new("title")]);
        named.Columns.Single(c => c.ColumnName == "title").IsNullable = false;
        await PolicyMigrator(onColumn).MigrateAsync(db);
        await db.ReconcileTableAsync(named);

        const string types = "SELECT type_desc FROM sys.indexes WHERE is_primary_key = 1 AND object_id = OBJECT_ID(@name)";
        foreach (var table in new[] { onColumn, named })
        {
            Assert.Equal("NONCLUSTERED", await db.ExecuteScalarAsync<string>(types, new { name = $"rls.{table.TableName}" }));
            var read = await AssertCreatesTheSameAgainAsync(db, "rls", table.TableName);
            Assert.IsType<DmSqlServerNonclusteredPrimaryKey>(Assert.Single(read.ProviderElements));
            Assert.Empty((await db.GetTableReconciliationPlanAsync(table)).Drift);

            // An existing key does not change. It is reported.
            table.ProviderElements.Clear();
            var plan = await db.GetTableReconciliationPlanAsync(table, applySafeAlterations: true);
            Assert.False(plan.HasChanges);
            Assert.Contains("nonclustered", Assert.Single(plan.Drift).Description, StringComparison.Ordinal);
        }

        await db.CreateTableIfNotExistsAsync(Guide("in_order"));
        Assert.Empty((await db.GetTableAsync("rls", "in_order"))!.ProviderElements);
        var other = Guide("in_order", new DmSqlServerNonclusteredPrimaryKey());
        Assert.Contains("is clustered", Assert.Single((await db.ReconcileTableAsync(other)).Drift).Description, StringComparison.Ordinal);

        // A clustered index says it already
        var clustered = Guide("by_title");
        clustered.Indexes.Add(new DmSqlServerIndex("ix_title", [new("title")]) { IsClustered = true });
        await db.CreateTableIfNotExistsAsync(clustered);
        await AssertCreatesTheSameAgainAsync(db, "rls", "by_title");
        Assert.Empty((await db.GetTableReconciliationPlanAsync(clustered)).Drift);
    }

    [Fact]
    public async Task A_declared_rename_renames_the_policy_Async()
    {
        using var db = await OpenPolicyDatabaseAsync();
        await PolicyMigrator(Guide("renaming", new DmSqlServerPolicy("old_name", Org, Org))).MigrateAsync(db);

        var v2 = Guide("renaming", new DmSqlServerPolicy("new_name", User, User, previousNames: ["older_name", "old_name"]));
        var plan = await db.GetTableReconciliationPlanAsync(v2, applySafeAlterations: true);
        DmProviderElementChangeType[] expected = [DmProviderElementChangeType.Renamed, DmProviderElementChangeType.Changed];
        Assert.Equal(expected, plan.ProviderElementChanges.Select(c => c.ChangeType));

        // Without permission to change it, only the name follows the model
        var renamed = await db.ReconcileTableAsync(v2);
        Assert.Equal([DmProviderElementChangeType.Renamed], renamed.ProviderElementChanges.Select(c => c.ChangeType));
        Assert.Equal(Org, Assert.Single(await db.SqlServer().GetPoliciesAsync("rls", "renaming")).Filter);
        await PolicyMigrator(v2).MigrateAsync(db);
        var stored = Assert.Single(await db.SqlServer().GetPoliciesAsync("rls", "renaming"));
        Assert.Equal(("new_name", User), (stored.Name, stored.Filter));
        Assert.Equal(
            ["new_name_filter"],
            await db.QueryAsync<string>("SELECT name FROM sys.objects WHERE type = 'IF' AND schema_id = SCHEMA_ID('rls')")
        );
    }

    /// <summary>
    /// SQL Server refuses every change to a table that a policy uses. A declared policy steps aside; one that nothing would
    /// create again does not, and the run does not fail.
    /// </summary>
    [Fact]
    public async Task Columns_and_tables_that_policies_use_can_be_changed_Async()
    {
        using var db = await OpenPolicyDatabaseAsync();
        DmTable Model(string name, int length, params DmProviderElement[] elements)
        {
            var table = Guide(name, elements);
            table.Columns.Single(c => c.ColumnName == "title").Length = length;
            return table;
        }

        const string titled = "title <> N'x' AND is_posted = 1";
        await PolicyMigrator(Model("columns", 50, new DmSqlServerPolicy("columns_policy", titled))).MigrateAsync(db);

        // Wider
        var wider = Model("columns", 80, new DmSqlServerPolicy("columns_policy", titled));
        Assert.Empty((await db.GetTableReconciliationPlanAsync(wider, applySafeAlterations: true)).Blocked);
        var result = (await PolicyMigrator(wider).MigrateAsync(db)).Tables[0].Reconciliation!;
        Assert.Single(result.Altered);
        var change = Assert.Single(result.ProviderElementChanges);
        Assert.Equal(("columns_policy", DmProviderElementChangeType.Changed), (change.Name, change.ChangeType));

        // The table and a column get other names, and the default name of the policy goes along with that of the table
        var renamed = Model("columns2", 80, new DmSqlServerPolicy("columns2_policy", "headline <> N'x' AND is_posted = 1"));
        renamed.PreviousNames = ["columns"];
        var headline = renamed.Columns.Single(c => c.ColumnName == "title");
        headline.ColumnName = "headline";
        headline.PreviousNames = ["title"];
        Assert.Empty((await db.GetTableReconciliationPlanAsync(renamed)).Blocked);
        var migrated = await PolicyMigrator(renamed).MigrateAsync(db);
        Assert.True(migrated.IsComplete);
        Assert.Equal(2, migrated.Tables[0].Reconciliation!.Renamed.Count);
        Assert.Equal(["columns2_policy"], await db.SqlServer().GetPolicyNamesAsync("rls", "columns2"));

        // Both the policy and its column go away
        var without = Guide("columns2", new DmSqlServerDroppedPolicy("columns2_policy"));
        without.Columns.RemoveAll(c => c.ColumnName is "title" or "is_posted");
        without.DroppedColumns = ["headline", "is_posted"];
        migrated = await PolicyMigrator(without).MigrateAsync(db);
        Assert.True(migrated.IsComplete);
        Assert.Equal(2, migrated.Tables[0].Reconciliation!.Dropped.Count);
        Assert.Empty(await db.SqlServer().GetPolicyNamesAsync("rls", "columns2"));

        // One that is not in a model
        await ExecuteEachAsync(
            db,
            "CREATE FUNCTION rls.shared_only(@s bit) RETURNS TABLE WITH SCHEMABINDING AS RETURN SELECT 1 AS ok WHERE @s = 1",
            "CREATE SECURITY POLICY rls.by_hand ADD FILTER PREDICATE rls.shared_only(is_shared) ON rls.columns2"
        );
        var blocked = Guide("columns2");
        blocked.Columns.RemoveAll(c => c.ColumnName is "title" or "is_posted" or "is_shared");
        blocked.DroppedColumns = ["is_shared"];
        migrated = await PolicyMigrator(blocked).MigrateAsync(db);
        Assert.False(migrated.IsComplete);
        Assert.Contains(migrated.Tables[0].Reconciliation!.Blocked, b => b.Name == "is_shared");
        Assert.Equal(["by_hand"], await db.SqlServer().GetPolicyNamesAsync("rls", "columns2"));
        Assert.Equal("EXISTS (SELECT 1 FROM [rls].[shared_only]([is_shared]))", (await db.SqlServer().GetPolicyAsync("rls", "columns2", "by_hand"))!.Filter);
    }

    [Fact]
    public async Task Policies_of_other_tables_do_not_block_a_column_change_Async()
    {
        using var db = await OpenPolicyDatabaseAsync();
        const string admin = "EXISTS (SELECT 1 FROM {schema}.members AS m WHERE m.role = N'admin')";
        static DmTable Members(int length)
        {
            var table = Guide("members");
            table.Columns.Single(c => c.ColumnName == "role").Length = length;
            return table;
        }

        var papers = Guide("papers", new DmSqlServerPolicy("admins", admin));
        Assert.True((await PolicyMigrator(papers, Members(20)).MigrateAsync(db)).IsComplete);

        // Only "members" changes
        var result = await PolicyMigrator(papers, Members(40)).MigrateAsync(db);
        Assert.True(result.IsComplete);
        Assert.Single(result.Tables[1].Reconciliation!.Altered);
        Assert.Equal(DmTableMigrationOutcome.Unchanged, result.Tables[0].Outcome);
        var again = Assert.Single(result.Tables[0].Reconciliation!.ProviderElementChanges);
        Assert.Equal(("admins", DmProviderElementChangeType.Changed), (again.Name, again.ChangeType));
        Assert.Equal(["admins"], await db.SqlServer().GetPolicyNamesAsync("rls", "papers"));

        // Without the model of "papers", nothing would create the policy again
        result = await PolicyMigrator(Members(60)).MigrateAsync(db);
        Assert.Contains(result.Tables[0].Reconciliation!.Blocked, b => b.Name == "role");
        Assert.Equal(["admins"], await db.SqlServer().GetPolicyNamesAsync("rls", "papers"));
    }

    [Fact]
    public async Task Policies_step_aside_for_a_collation_Async()
    {
        using var db = await OpenPolicyDatabaseAsync();
        const string collation = "Latin1_General_BIN2";
        static DmTable Members(bool withCollation)
        {
            var table = Guide("members", new DmSqlServerPolicy("admins", "role = N'admin'"));
            if (withCollation)
            {
                table.Columns.Single(c => c.ColumnName == "role").SetCollation(DbProviderType.SqlServer, collation);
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
        Assert.Equal(["admins"], await db.SqlServer().GetPolicyNamesAsync("rls", "members"));
        Assert.Equal(collation, (await db.GetColumnAsync("rls", "members", "role"))!.GetCollation(DbProviderType.SqlServer));
    }

    [Fact]
    public async Task A_policy_that_cannot_be_created_rolls_everything_back_Async()
    {
        using var db = await OpenPolicyDatabaseAsync();
        var table = Guide("failing", new DmSqlServerPolicy("p", "no_such_column = 1"));
        await Assert.ThrowsAnyAsync<DbException>(() => PolicyMigrator(table).MigrateAsync(db));
        Assert.False(await db.DoesTableExistAsync("rls", "failing"));
        await Assert.ThrowsAnyAsync<DbException>(() => db.CreateTableIfNotExistsAsync(table));
        Assert.False(await db.DoesTableExistAsync("rls", "failing"));
        await Assert.ThrowsAnyAsync<DbException>(() => db.CreateTablesIfNotExistsAsync([Guide("fine"), table]));
        Assert.False(await db.DoesTableExistAsync("rls", "fine"));

        // The old policy stays when the new one is refused
        await PolicyMigrator(Guide("failing", new DmSqlServerPolicy("p", Org))).MigrateAsync(db);
        await Assert.ThrowsAnyAsync<DbException>(() => PolicyMigrator(table).MigrateAsync(db));
        Assert.Equal(Org, Assert.Single(await db.SqlServer().GetPoliciesAsync("rls", "failing")).Filter);
        await Assert.ThrowsAnyAsync<DbException>(() =>
            db.SqlServer().AlterPolicyIfExistsAsync("rls", "failing", new DmSqlServerPolicy("p", "no_such_column = 1"))
        );
        Assert.Equal(Org, Assert.Single(await db.SqlServer().GetPoliciesAsync("rls", "failing")).Filter);
    }

    [Fact]
    public async Task An_older_model_does_not_restore_an_old_policy_Async()
    {
        using var db = await OpenPolicyDatabaseAsync();
        var v1 = Guide("rolling", new DmSqlServerPolicy("p", "1 = 1"));
        await PolicyMigrator(v1).MigrateAsync(db);
        await PolicyMigrator(Guide("rolling", new DmSqlServerPolicy("p", Org))).MigrateAsync(db);

        var old = Assert.Single((await PolicyMigrator(v1).MigrateAsync(db)).Tables);
        Assert.Equal(DmTableMigrationOutcome.Superseded, old.Outcome);
        Assert.Equal(Org, (await db.SqlServer().GetPoliciesAsync("rls", "rolling"))[0].Filter);

        await PolicyMigrator(v1).MigrateAsync(db, force: true);
        Assert.Equal("1 = 1", (await db.SqlServer().GetPoliciesAsync("rls", "rolling"))[0].Filter);
    }

    [Fact]
    public async Task Each_tenant_schema_gets_policies_that_name_its_own_tables_Async()
    {
        using var db = await OpenPolicyDatabaseAsync();
        const string order = "EXISTS (SELECT 1 FROM {schema}.orders AS o WHERE o.id = order_lines.order_id)";
        var lines = Guide("order_lines", new DmSqlServerPolicy("lines_policy", order));
        var orders = Guide("orders", new DmSqlServerPolicy("orders_policy", Org));
        lines.SchemaName = orders.SchemaName = null;
        string[] schemas = ["rls_a", "rls_b", "rls_c", "rls_d"];
        foreach (var schema in schemas)
        {
            await DropAllAsync(db, schema);
        }

        var result = await PolicyMigrator(lines, orders).MigrateSchemasAsync(OpenAnotherConnectionForPolicies, schemas, 4);
        Assert.Empty(result.Failed);
        foreach (var schema in schemas)
        {
            var policy = Assert.Single(await db.SqlServer().GetPoliciesAsync(schema, "order_lines"));
            Assert.Contains($"[{schema}].orders", policy.Filter, StringComparison.Ordinal);
            await DropAllAsync(db, schema);
        }
    }

    /// <summary>
    /// While a policy is being replaced, another connection waits for the table, also one that reads uncommitted rows.
    /// </summary>
    [Fact]
    public async Task No_connection_reads_the_table_while_its_policy_is_replaced_Async()
    {
        using var db = await OpenPolicyDatabaseAsync();
        await db.CreateTableIfNotExistsAsync(Guide("guarded", new DmSqlServerPolicy("p", Org, Org)));
        using var other = await OpenConnectionAsync();
        await other.ExecuteAsync("SET LOCK_TIMEOUT 0");
        using var tx = db.BeginTransaction();
        await db.SqlServer().DropPolicyIfExistsAsync("rls", "guarded", "p", tx);
        foreach (var hint in new[] { string.Empty, "WITH (NOLOCK)", "WITH (READPAST)" })
        {
            var error = await Assert.ThrowsAnyAsync<DbException>(() => other.QueryAsync($"SELECT id FROM rls.guarded {hint}"));
            Assert.Equal(DmDatabaseErrorKind.Timeout, DmDatabaseErrors.Classify(error));
        }
    }

    [Fact]
    public async Task Policy_methods_work_one_by_one_Async()
    {
        using var db = await OpenPolicyDatabaseAsync();
        await db.CreateTableIfNotExistsAsync<PolicyProject>();
        var ms = db.SqlServer();
        Assert.True(await ms.DropPolicyIfExistsAsync<PolicyProject>("policy_projects_policy"));

        var policy = new DmSqlServerPolicy("Own_Rows", Org, Org);
        Assert.True(await ms.CreatePolicyIfNotExistsAsync<PolicyProject>(policy));
        Assert.False(await ms.CreatePolicyIfNotExistsAsync(typeof(PolicyProject), policy));
        Assert.False(await ms.CreatePolicyIfNotExistsAsync("rls", "policy_projects", "Own_Rows", Org));
        Assert.True(await ms.DoesPolicyExistAsync<PolicyProject>("Own_Rows"));
        Assert.True(await ms.AlterPolicyIfExistsAsync<PolicyProject>(new DmSqlServerPolicy("Own_Rows", Org, blockInsert: Org)));
        Assert.False(await ms.AlterPolicyIfExistsAsync<PolicyProject>(new DmSqlServerPolicy("other", Org)));
        Assert.Equal(Org, Assert.Single(await ms.GetPoliciesAsync<PolicyProject>("own*")).BlockInsert);
        Assert.Empty(await ms.GetPoliciesAsync<PolicyProject>("other*"));
        Assert.True(await ms.SetPolicyEnabledIfExistsAsync<PolicyProject>("Own_Rows", isEnabled: false));
        Assert.False(await ms.SetPolicyEnabledIfExistsAsync<PolicyProject>("other", isEnabled: false));
        Assert.False((await ms.GetPolicyAsync<PolicyProject>("Own_Rows"))!.IsEnabled);
        Assert.True(await ms.RenamePolicyIfExistsAsync<PolicyProject>("Own_Rows", "renamed"));
        Assert.False(await ms.RenamePolicyIfExistsAsync<PolicyProject>("Own_Rows", "renamed"));
        var renamed = await ms.GetPolicyAsync<PolicyProject>("renamed");
        Assert.Equal((Org, Org, false), (renamed!.Filter, renamed.BlockInsert, renamed.IsEnabled));
        Assert.True(await ms.DropPolicyIfExistsAsync<PolicyProject>("renamed"));
        Assert.False(await ms.DropPolicyIfExistsAsync<PolicyProject>("renamed"));
        await Assert.ThrowsAsync<InvalidOperationException>(() => ms.CreatePolicyIfNotExistsAsync("rls", "no_table", policy));

        // One policy for two tables, made by hand
        await db.CreateTableIfNotExistsAsync(Guide("second"));
        await ExecuteEachAsync(
            db,
            "CREATE FUNCTION rls.positive(@id int) RETURNS TABLE WITH SCHEMABINDING AS RETURN SELECT 1 AS ok WHERE @id > 0",
            "CREATE SECURITY POLICY rls.two ADD FILTER PREDICATE rls.positive(id) ON rls.policy_projects, ADD FILTER PREDICATE rls.positive(id) ON rls.second"
        );
        Assert.Contains("positive", (await ms.GetPolicyAsync<PolicyProject>("two"))!.Filter, StringComparison.Ordinal);
        Assert.True(await ms.RenamePolicyIfExistsAsync<PolicyProject>("two", "both"));
        var error = await Assert.ThrowsAsync<InvalidOperationException>(() => ms.DropPolicyIfExistsAsync<PolicyProject>("both"));
        Assert.Contains("other tables", error.Message, StringComparison.Ordinal);
        await Assert.ThrowsAnyAsync<DbException>(() => db.DropTableIfExistsAsync("rls", "second"));
        Assert.Equal(["both"], await ms.GetPolicyNamesAsync("rls", "second"));
    }

    [Fact]
    public async Task Permissions_can_be_given_denied_and_taken_away_Async()
    {
        using var db = await OpenPolicyDatabaseAsync();
        await db.CreateTableIfNotExistsAsync(Guide("methods"));
        var ms = db.SqlServer();
        const DmSqlServerTablePrivileges readAndAdd = DmSqlServerTablePrivileges.Select | DmSqlServerTablePrivileges.Insert;
        Assert.True(await ms.GrantAsync("rls", "methods", "dm_app", readAndAdd));
        Assert.False(await ms.GrantAsync("rls", "methods", "dm_app", DmSqlServerTablePrivileges.Insert));
        Assert.True(await ms.DoesGrantExistAsync("rls", "methods", "dm_app", readAndAdd));
        Assert.False(await ms.DoesGrantExistAsync("rls", "methods", "dm_app", DmSqlServerTablePrivileges.ReadWrite));
        Assert.True(await ms.DenyAsync("rls", "methods", "dm_app", DmSqlServerTablePrivileges.Insert));
        Assert.False(await ms.DenyAsync("rls", "methods", "dm_app", DmSqlServerTablePrivileges.Insert));
        Assert.True(await ms.DoesDenialExistAsync("rls", "methods", "dm_app", DmSqlServerTablePrivileges.Insert));
        Assert.Equal(DmSqlServerTablePrivileges.Select, (await ms.GetGrantAsync("rls", "methods", "dm_app"))!.Privileges);
        Assert.Equal(DmSqlServerTablePrivileges.Insert, (await ms.GetDenialAsync("rls", "methods", "dm_app"))!.Privileges);
        Assert.Single(await ms.GetDenialsAsync("rls", "methods"));
        Assert.True(await ms.RevokeAsync("rls", "methods", "dm_app", readAndAdd));
        Assert.False(await ms.RevokeAsync("rls", "methods", "dm_app", readAndAdd));
        Assert.Null(await ms.GetGrantAsync("rls", "methods", "dm_app"));
        Assert.True(await ms.GrantAsync("rls", "methods", "public", DmSqlServerTablePrivileges.Select));
        Assert.Equal("public", Assert.Single(await ms.GetGrantsAsync("rls", "methods")).Role);
    }

    [Fact]
    public async Task Roles_logins_and_users_have_the_standard_methods_Async()
    {
        using var db = await OpenPolicyDatabaseAsync();
        var ms = db.SqlServer();
        const string password = "It's a ]Pässw0rd;--";
        foreach (var name in new[] { "Dm User", "dm_user2" })
        {
            await ms.DropUserIfExistsAsync(name);
        }

        foreach (var name in new[] { "Dm Login", "dm_login2" })
        {
            await ms.DropLoginIfExistsAsync(name);
        }

        foreach (var name in new[] { "Dm ]Role", "dm_role2" })
        {
            await ms.DropRoleIfExistsAsync(name);
        }

        Assert.True(await ms.CreateRoleIfNotExistsAsync("Dm ]Role"));
        Assert.False(await ms.CreateRoleIfNotExistsAsync(new DmSqlServerRole("dm ]role")));
        Assert.Contains("Dm ]Role", await ms.GetRoleNamesAsync("dm*"));
        Assert.DoesNotContain(await ms.GetRoleNamesAsync(), r => r is "db_owner" or "public");
        Assert.Equal("dbo", (await ms.GetRoleAsync("Dm ]Role"))!.Owner);
        Assert.True(await ms.AlterRoleIfExistsAsync(new DmSqlServerRole("Dm ]Role", "dm_user")));
        Assert.Equal("dm_user", (await ms.GetRoleAsync("Dm ]Role"))!.Owner);
        Assert.True(await ms.RenameRoleIfExistsAsync("Dm ]Role", "dm_role2"));
        Assert.False(await ms.RenameRoleIfExistsAsync("Dm ]Role", "x"));
        Assert.False(await ms.AlterRoleIfExistsAsync(new DmSqlServerRole("Dm ]Role", "dbo")));

        await Assert.ThrowsAsync<ArgumentException>(() => ms.CreateLoginIfNotExistsAsync(new DmSqlServerLogin("Dm Login")));
        Assert.True(await ms.CreateLoginIfNotExistsAsync("Dm Login", password, "master"));
        Assert.False(await ms.CreateLoginIfNotExistsAsync("Dm Login", password));
        var login = await ms.GetLoginAsync("Dm Login");
        Assert.True(login is { DefaultDatabase: "master", IsEnabled: true, ChecksPasswordPolicy: true, Password: null });
        Assert.Contains("Dm Login", await ms.GetLoginNamesAsync("dm*"));

        Assert.True(await ms.CreateUserIfNotExistsAsync("Dm User", "Dm Login", "rls"));
        Assert.False(await ms.CreateUserIfNotExistsAsync(new DmSqlServerUser("Dm User")));
        var user = await ms.GetUserAsync("Dm User");
        Assert.Equal(("Dm Login", "rls"), (user!.LoginName, user.DefaultSchema));
        Assert.DoesNotContain(await ms.GetUserNamesAsync(), u => u is "dbo" or "guest" or "sys");

        async Task<string?> LogInAsync(string name)
        {
            var settings = new DbConnectionStringBuilder { ConnectionString = fixture.ConnectionString };
            foreach (var key in settings.Keys.Cast<string>().Where(k => k.ToUpperInvariant() is "USER ID" or "UID" or "PASSWORD" or "PWD").ToList())
            {
                settings.Remove(key);
            }

            settings["User ID"] = name;
            settings["Password"] = password;
            settings["Pooling"] = "false";
#pragma warning disable CS0618 // Type or member is obsolete
            using var connection = new System.Data.SqlClient.SqlConnection(settings.ConnectionString);
#pragma warning restore CS0618 // Type or member is obsolete
            return await connection.ExecuteScalarAsync<string>("SELECT USER_NAME()");
        }

        Assert.Equal("Dm User", await LogInAsync("Dm Login"));
        Assert.True(await ms.RenameUserIfExistsAsync("Dm User", "dm_user2"));
        Assert.True(await ms.AlterUserIfExistsAsync(new DmSqlServerUser("dm_user2", defaultSchema: "dbo")));
        Assert.True(await ms.AlterUserIfExistsAsync(new DmSqlServerUser("dm_user2")));
        Assert.Equal(("Dm Login", "dbo"), ((await ms.GetUserAsync("dm_user2"))!.LoginName, (await ms.GetUserAsync("dm_user2"))!.DefaultSchema));

        // Without a password, the login keeps the one it has
        Assert.True(await ms.RenameLoginIfExistsAsync("Dm Login", "dm_login2"));
        Assert.True(await ms.AlterLoginIfExistsAsync(new DmSqlServerLogin("dm_login2", checksPasswordPolicy: false)));
        Assert.False((await ms.GetLoginAsync("dm_login2"))!.ChecksPasswordPolicy);
        Assert.Equal("dm_user2", await LogInAsync("dm_login2"));
        await ms.AlterLoginIfExistsAsync(new DmSqlServerLogin("dm_login2", isEnabled: false));
        await Assert.ThrowsAnyAsync<DbException>(() => LogInAsync("dm_login2"));

        Assert.True(await ms.AddRoleMemberIfNotExistsAsync("dm_role2", "dm_user2"));
        Assert.False(await ms.AddRoleMemberIfNotExistsAsync("dm_role2", "dm_user2"));
        Assert.True(await ms.AddRoleMemberIfNotExistsAsync("dm_role2", "dm_app"));
        Assert.True(await ms.DoesRoleMemberExistAsync("dm_role2", "dm_app"));
        Assert.True(await ms.RemoveRoleMemberIfExistsAsync("dm_role2", "dm_app"));
        Assert.False(await ms.RemoveRoleMemberIfExistsAsync("dm_role2", "dm_app"));
        Assert.Equal(["dm_user2"], await ms.GetRoleMemberNamesAsync("dm_role2"));

        // SQL Server refuses to drop a role with members
        Assert.True(await ms.DropRoleIfExistsAsync("dm_role2"));
        Assert.False(await ms.DropRoleIfExistsAsync("dm_role2"));
        Assert.True(await ms.DropLoginIfExistsAsync("dm_login2"));
        Assert.False(await ms.DoesLoginExistAsync("dm_login2"));
        Assert.Null((await ms.GetUserAsync("dm_user2"))!.LoginName);
        Assert.True(await ms.DropUserIfExistsAsync("dm_user2"));
        Assert.False(await ms.DropUserIfExistsAsync("dm_user2"));
    }

    [Fact]
    public async Task A_dropped_table_takes_its_policy_along_Async()
    {
        using var db = await OpenPolicyDatabaseAsync();
        var going = Guide("going", new DmSqlServerPolicy("going_policy", Org));
        await PolicyMigrator(going).MigrateAsync(db);
        var result = await PolicyMigrator().DropTable("rls", "going").MigrateAsync(db);
        Assert.True(Assert.Single(result.TableDrops).Dropped);
        Assert.False(await db.DoesTableExistAsync("rls", "going"));
        Assert.Equal(0, await db.ExecuteScalarAsync<int>("SELECT COUNT(*) FROM sys.security_policies WHERE name = 'going_policy'"));
    }

    [Fact]
    public async Task A_column_with_its_own_collation_compares_the_same_way_in_a_policy_Async()
    {
        using var db = await OpenPolicyDatabaseAsync();
        await db.ExecuteAsync(
            "CREATE TABLE rls.collated (id int NOT NULL, title nvarchar(50) COLLATE Latin1_General_CS_AS); INSERT INTO rls.collated VALUES (1, N'a'), (2, N'A')"
        );
        await db.SqlServer().CreatePolicyIfNotExistsAsync("rls", "collated", "p", "title = N'a'");
        Assert.Equal([1], await db.QueryAsync<int>("SELECT id FROM rls.collated"));
    }

    [Theory]
    [InlineData("1 = 1) RETURN SELECT 1 WHERE (1 = 1")]
    [InlineData("1 = 1); DROP TABLE x")]
    [InlineData("1 = 1 -- comment")]
    [InlineData("(1 = 1")]
    [InlineData("title = 'open")]
    [InlineData("[a'] = 1); DROP TABLE x; SELECT ([b'] = 1")]
    [InlineData("[(] = 1) UNION ALL SELECT 1 WHERE (1 = [)]")]
    [InlineData("EXISTS (DELETE FROM t)")]
    public async Task A_condition_that_is_more_than_a_condition_is_refused_Async(string condition)
    {
        using var db = await OpenPolicyDatabaseAsync();
        var table = Guide("refused", new DmSqlServerPolicy("p", condition));
        await Assert.ThrowsAsync<ArgumentException>(() => PolicyMigrator(table).MigrateAsync(db));
        Assert.False(await db.DoesTableExistAsync("rls", "refused"));
    }

    /// <summary>
    /// SQL Server keeps a transaction open after an error, so a caller that commits must not have lost the policy.
    /// </summary>
    [Fact]
    public async Task A_failure_in_a_transaction_of_the_caller_keeps_the_policy_Async()
    {
        using var db = await OpenPolicyDatabaseAsync();
        var ms = db.SqlServer();
        var table = Guide("failing", new DmSqlServerPolicy("failing_policy", Org, Org));
        await db.CreateTableIfNotExistsAsync(table);
        var broken = new DmSqlServerPolicy("failing_policy", "no_such_function(id) = 1", Org);

        async Task FailAndCommitAsync(Func<IDbTransaction, Task> change)
        {
            using (var tx = db.BeginTransaction())
            {
                await Assert.ThrowsAnyAsync<Exception>(() => change(tx));

                // Some errors end the transaction, and then nothing was changed
                if (tx.Connection is not null)
                {
                    tx.Commit();
                }
            }

            Assert.Equal(Org, (await ms.GetPolicyAsync("rls", "failing", "failing_policy"))?.Filter);
        }

        await FailAndCommitAsync(tx => ms.AlterPolicyIfExistsAsync("rls", "failing", broken, tx));
        await FailAndCommitAsync(tx => db.ReconcileTableAsync(Guide("failing", broken), applySafeAlterations: true, tx: tx));

        // A table that another one refers to cannot be dropped
        await db.ExecuteAsync("CREATE TABLE rls.refers (id int REFERENCES rls.failing (id))");
        await FailAndCommitAsync(tx => db.DropTableIfExistsAsync("rls", "failing", tx));
        await db.ExecuteAsync("DROP TABLE rls.refers");

        // A new table does not stay without its policy
        using (var tx = db.BeginTransaction())
        {
            await Assert.ThrowsAnyAsync<Exception>(() => db.CreateTableIfNotExistsAsync(Guide("failing2", broken), tx));
            tx.Commit();
        }

        Assert.False(await db.DoesTableExistAsync("rls", "failing2"));
    }

    [Fact]
    public async Task Contradictory_policies_are_refused_Async()
    {
        using var db = await OpenPolicyDatabaseAsync();
        var p = new DmSqlServerPolicy("p", "1 = 1");
        DmProviderElement[][] contradictions =
        [
            [p, new DmSqlServerPolicy("q", "1 = 1")],
            [p, new DmSqlServerDroppedPolicy("P")],
            [new DmSqlServerPolicy("q", "1 = 1", previousNames: ["Q"])],
            [new DmSqlServerPolicy("q", "1 = 1", previousNames: ["p"]), new DmSqlServerDroppedPolicy("p")],
        ];
        foreach (var elements in contradictions)
        {
            await Assert.ThrowsAsync<InvalidOperationException>(() => PolicyMigrator(Guide("contra", elements)).MigrateAsync(db));
        }

        Assert.Throws<ArgumentException>(() => new DmSqlServerPolicy("p"));
        Assert.Throws<ArgumentException>(() => new DmSqlServerPolicy("p", block: Org, blockDelete: Org));
        Assert.Throws<ArgumentException>(() => new DmSqlServerPolicy(new string('p', 101), Org));
    }

    private async Task<IDbConnection> OpenPolicyDatabaseAsync()
    {
        var db = await OpenConnectionAsync();
        await DropAllAsync(db, "rls");
        await db.ExecuteAsync("CREATE SCHEMA rls");
        foreach (var role in new[] { "dm_app", "catalog_admin", "service" })
        {
            await db.SqlServer().CreateRoleIfNotExistsAsync(role);
        }

        await db.SqlServer().CreateUserIfNotExistsAsync("dm_user");
        await db.SqlServer().AddRoleMemberIfNotExistsAsync("dm_app", "dm_user");
        return db;
    }

    [Fact]
    public async Task A_run_with_policies_waits_no_longer_than_the_lock_timeout_Async()
    {
        using var db = await OpenPolicyDatabaseAsync();
        using var other = OpenAnotherConnectionForPolicies();
        var table = Guide("projects", new DmSqlServerPolicy("projects_policy", Org, Org));
        var waited = TimeSpan.Zero;

        // The first run has not committed the ledger that it created
        var migrator = PolicyMigrator(table)
            .AfterChanges(async _ =>
            {
                var second = new DmMigrator(
                    new DmMigrationOptions { SchemaName = "rls", LockTimeout = TimeSpan.FromSeconds(1) }
                ).AddTable(table);
                var watch = System.Diagnostics.Stopwatch.StartNew();
                await Assert.ThrowsAsync<TimeoutException>(() => second.MigrateAsync(other));
                waited = watch.Elapsed;
            });
        Assert.True((await migrator.MigrateAsync(db)).IsComplete);
        Assert.InRange(waited, TimeSpan.FromSeconds(0.5), TimeSpan.FromSeconds(15));
    }

    private IDbConnection OpenAnotherConnectionForPolicies()
    {
        var db = OpenConnectionAsync().GetAwaiter().GetResult();
        return db;
    }

    /// <summary>
    /// Drops a schema with everything in it, policies first.
    /// </summary>
    private static Task DropAllAsync(IDbConnection db, string schema) =>
        db.ExecuteAsync(
            $"""
            DECLARE @sql nvarchar(max) = N'';
            SELECT @sql += N'DROP SECURITY POLICY {schema}.' + QUOTENAME(name) + N';' FROM sys.security_policies WHERE schema_id = SCHEMA_ID('{schema}');
            SELECT @sql += N'DROP FUNCTION {schema}.' + QUOTENAME(name) + N';' FROM sys.objects WHERE type = 'IF' AND schema_id = SCHEMA_ID('{schema}');
            SELECT @sql += N'DROP TABLE {schema}.' + QUOTENAME(name) + N';' FROM sys.tables WHERE schema_id = SCHEMA_ID('{schema}');
            SELECT @sql += N'DROP SCHEMA {schema};' WHERE SCHEMA_ID('{schema}') IS NOT NULL;
            EXEC (@sql);
            """
        );

    // SQL Server creates a function only in a batch of its own
    private static async Task ExecuteEachAsync(IDbConnection db, params string[] statements)
    {
        foreach (var sql in statements)
        {
            await db.ExecuteAsync(sql);
        }
    }

    private static Task SetOrgAsync(IDbConnection db, Guid? org) =>
        db.ExecuteAsync("EXEC sp_set_session_context @key = N'app.organization_id', @value = @org", new { org = org?.ToString() });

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
    [DmSqlServerPolicy(Filter = Org, Block = Org)]
    [DmSqlServerGrant("dm_app", DmSqlServerTablePrivileges.ReadWrite)]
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

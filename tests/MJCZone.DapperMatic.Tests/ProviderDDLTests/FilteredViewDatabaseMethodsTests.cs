using System.Data;
using System.Data.Common;
using System.Globalization;
using Dapper;
using MJCZone.DapperMatic.DataAnnotations;
using MJCZone.DapperMatic.Migrations;
using MJCZone.DapperMatic.Models;
using MJCZone.DapperMatic.Security;
using MySql.Data.MySqlClient;
using Xunit.Abstractions;

namespace MJCZone.DapperMatic.Tests.ProviderDDLTests;

/// <summary>
/// What only MySQL and MariaDB have: filtered views, which take the place of row-level security policies.
/// </summary>
public abstract class FilteredViewDatabaseMethodsTests(ITestOutputHelper output) : DatabaseMethodsTests(output)
{
    private const string Org = "organization_id = fv_org_id()";
    private const string Org1 = "11111111-1111-1111-1111-111111111111";
    private const string Org2 = "22222222-2222-2222-2222-222222222222";
    private const string AppPassword = "It's a \\Passw0rd;--";

    /// <summary>
    /// The filtered views of docs/guide/row-level-security.md, as models. They are created, and a second look finds nothing
    /// to change.
    /// </summary>
    [Fact]
    public async Task Every_filtered_view_of_the_guide_is_created_and_compares_as_equal_Async()
    {
        using var db = await OpenFilteredViewDatabaseAsync();
        const string order = "EXISTS (SELECT 1 FROM {schema}.fv_orders AS o WHERE o.id = fv_order_lines.order_id)";
        DmTable[] tables =
        [
            Guide("fv_projects", new DmMySqlFilteredView("fv_my_projects", Org)),
            Guide(
                "fv_templates",
                new DmMySqlFilteredView("fv_all_templates", $"{Org} OR organization_id IS NULL"),
                new DmMySqlFilteredView("fv_my_templates", Org)
            ),
            Guide("fv_orders", new DmMySqlFilteredView("fv_my_orders", Org)),
            Guide("fv_order_lines", new DmMySqlFilteredView("fv_my_order_lines", order)),
            Guide("fv_sites", new DmMySqlFilteredView("fv_my_sites", "FIND_IN_SET(organization_id, fv_org_ids())")),
            Guide("fv_odd", new DmMySqlFilteredView("fv_my_odd", "`title` <> 'organization_id' AND fv_odd.role = 'it''s é'", false)),
        ];
        var result = await FilteredViewMigrator(tables).MigrateAsync(db);
        Assert.True(result.IsComplete);
        foreach (var table in tables)
        {
            var stored = await db.MySql().GetFilteredViewsAsync(null, table.TableName);
            Assert.Equal(
                table.ProviderElements.OfType<DmMySqlFilteredView>().Select(v => (v.Name, v.Where, v.CheckWrites)),
                stored.Select(v => (v.Name, v.Where, v.CheckWrites))
            );
            var plan = await db.GetTableReconciliationPlanAsync(table, applySafeAlterations: true, applyDrops: true);
            Assert.False(plan.HasChanges, string.Join("; ", plan.ProviderElementChanges));
            Assert.Empty(plan.Drift);
        }

        var forced = await FilteredViewMigrator(tables).MigrateAsync(db, force: true);
        Assert.All(forced.Tables, t => Assert.False(t.Reconciliation!.Changed));

        // What was read creates the same tables again. The view of another table uses the one that is left out.
        foreach (var name in tables.Select(t => t.TableName).Where(n => n != "fv_orders"))
        {
            var read = await AssertCreatesTheSameAgainAsync(db, null, name);
            Assert.NotEmpty(read.ProviderElements);
        }
    }

    [Fact]
    public async Task The_application_user_sees_and_writes_only_its_own_rows_Async()
    {
        using var db = await OpenFilteredViewDatabaseAsync();
        var migrated = await FilteredViewMigrator().AddTable<FilteredProject>().MigrateAsync(db);
        var changes = Assert.Single(migrated.Tables).Reconciliation!.ProviderElementChanges;
        Assert.Equal(
            [("filtered view", "fv_my_projects"), ("grant", "fv_app on fv_my_projects")],
            changes.Select(c => (c.Kind, c.Name))
        );
        await db.ExecuteAsync($"INSERT INTO fv_projects (organization_id, title) VALUES ('{Org1}', 'one'), ('{Org2}', 'two')");

        using var app = await ConnectAsync("fv_app", AppPassword);
        const string titles = "SELECT title FROM fv_my_projects ORDER BY title";
        const string insert = "INSERT INTO fv_my_projects (organization_id, title) VALUES (@org, @title)";
        Assert.Empty(await app.QueryAsync<string>(titles));
        await DmSession.SetAsync(app, new Dictionary<string, object?> { ["organization_id"] = Guid.Parse(Org1) });
        Assert.Equal(["one"], await app.QueryAsync<string>(titles));
        await app.ExecuteAsync(insert, new { org = Org1, title = "mine" });
        await Assert.ThrowsAnyAsync<DbException>(() => app.ExecuteAsync(insert, new { org = Org2, title = "theirs" }));
        await Assert.ThrowsAnyAsync<DbException>(() =>
            app.ExecuteAsync("UPDATE fv_my_projects SET organization_id = @Org2 WHERE title = 'one'", new { Org2 })
        );
        Assert.Equal(0, await app.ExecuteAsync("DELETE FROM fv_my_projects WHERE title = 'two'"));
        await Assert.ThrowsAnyAsync<DbException>(() => app.QueryAsync("SELECT * FROM fv_projects"));

        // The view uses the index of the table
        await db.ExecuteAsync("CREATE INDEX ix_fv ON fv_projects (organization_id)");
        await db.ExecuteAsync($"SET @organization_id = '{Org1}'");
        var key = (IDictionary<string, object?>)(await db.QueryAsync("EXPLAIN SELECT * FROM fv_my_projects")).First();
        Assert.Contains("ix_fv", $"{key["possible_keys"]}", StringComparison.Ordinal);

        // Permissions on the table itself go around the view
        await db.MySql().GrantAsync<FilteredProject>("fv_app", DmMySqlTablePrivileges.Select);
        var plan = await db.GetTableReconciliationPlanAsync<FilteredProject>();
        Assert.Contains("does not limit it", Assert.Single(plan.Drift).Description, StringComparison.Ordinal);

        // The class can be used without the migrator too, and its views go along with the table
        Assert.True(await db.DropTableIfExistsAsync<FilteredProject>());
        Assert.False(await db.DoesViewExistAsync(null, "fv_my_projects"));
        Assert.True(await db.CreateTableIfNotExistsAsync<FilteredProject>());
        Assert.True(await db.MySql().DoesFilteredViewExistAsync<FilteredProject>("fv_my_projects"));
        Assert.False((await db.ReconcileTableAsync<FilteredProject>()).Changed);
    }

    [Fact]
    public async Task Filtered_views_and_permissions_are_read_back_Async()
    {
        using var db = await OpenFilteredViewDatabaseAsync();
        await FilteredViewMigrator().AddTable<FilteredProject>().MigrateAsync(db);
        await db.MySql().GrantAsync<FilteredProject>("fv_app", DmMySqlTablePrivileges.Insert);

        var read = await AssertCreatesTheSameAgainAsync(db, null, "fv_projects");
        Assert.Equal("fv_my_projects", Assert.Single(read.ProviderElements.OfType<DmMySqlFilteredView>()).Name);
        Assert.Equal(
            [(null, DmMySqlTablePrivileges.Insert), ("fv_my_projects", DmMySqlTablePrivileges.ReadWrite)],
            read.ProviderElements.OfType<DmMySqlGrant>().Select(g => (g.On, g.Privileges)).OrderBy(g => g.On, StringComparer.Ordinal)
        );
        await db.MySql().RevokeAsync<FilteredProject>("fv_app", DmMySqlTablePrivileges.Insert);
    }

    [Fact]
    public async Task A_filtered_view_that_differs_is_changed_back_to_the_model_Async()
    {
        using var db = await OpenFilteredViewDatabaseAsync();
        DmTable Model(DmMySqlFilteredView view) => Guide("fv_changing", view);
        await FilteredViewMigrator(Model(new DmMySqlFilteredView("fv_v", "1 = 1"))).MigrateAsync(db);
        await db.MySql().GrantAsync(null, "fv_v", "fv_app", DmMySqlTablePrivileges.Select);

        async Task ExpectAsync(DmMySqlFilteredView view, string difference)
        {
            // Not asked to change anything, reconciliation only reports it
            var reported = await db.ReconcileTableAsync(Model(view));
            Assert.False(reported.Changed);
            Assert.Contains(difference, Assert.Single(reported.Drift).Description, StringComparison.Ordinal);

            var migrated = await FilteredViewMigrator(Model(view)).MigrateAsync(db, force: true);
            var change = Assert.Single(migrated.Tables[0].Reconciliation!.ProviderElementChanges);
            Assert.Equal(DmProviderElementChangeType.Changed, change.ChangeType);
            Assert.Contains(difference, change.Description, StringComparison.Ordinal);
            Assert.Equal(view.GetFacets(), (await db.MySql().GetFilteredViewAsync(null, "fv_changing", "fv_v"))!.GetFacets());

            // The permissions stay
            Assert.Equal("fv_app", Assert.Single(await db.MySql().GetGrantsAsync(null, "fv_v")).Role);
        }

        var own = new DmMySqlFilteredView("fv_v", Org);
        await ExpectAsync(own, "condition");
        await ExpectAsync(new DmMySqlFilteredView("fv_v", Org, checkWrites: false), "check of written rows");

        // A view that the application made itself is left alone
        await db.ExecuteAsync("CREATE OR REPLACE VIEW fv_v AS SELECT id FROM fv_changing");
        var kept = await db.ReconcileTableAsync(Model(own));
        Assert.Contains("not created by DapperMatic", Assert.Single(kept.Drift).Description, StringComparison.Ordinal);
        var refused = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            FilteredViewMigrator(Model(own)).MigrateAsync(db, force: true)
        );
        Assert.Contains("DapperMatic did not create it", refused.Message, StringComparison.Ordinal);
        Assert.Contains("`id`", (await db.QuerySingleAsync("SHOW CREATE VIEW fv_v") as IDictionary<string, object>)!["Create View"].ToString());
        Assert.DoesNotContain("title", (await db.QuerySingleAsync("SHOW CREATE VIEW fv_v") as IDictionary<string, object>)!["Create View"].ToString());
    }

    [Fact]
    public async Task An_older_model_does_not_restore_an_old_filtered_view_Async()
    {
        using var db = await OpenFilteredViewDatabaseAsync();
        var v1 = Guide("fv_rolling", new DmMySqlFilteredView("fv_v", "1 = 1"));
        await FilteredViewMigrator(v1).MigrateAsync(db);
        await FilteredViewMigrator(Guide("fv_rolling", new DmMySqlFilteredView("fv_v", Org))).MigrateAsync(db);
        var old = Assert.Single((await FilteredViewMigrator(v1).MigrateAsync(db)).Tables);
        Assert.Equal(DmTableMigrationOutcome.Superseded, old.Outcome);
        Assert.Equal(Org, (await db.MySql().GetFilteredViewAsync(null, "fv_rolling", "fv_v"))!.Where);
    }

    [Fact]
    public async Task Filtered_views_follow_changes_of_the_table_Async()
    {
        using var db = await OpenFilteredViewDatabaseAsync();
        var v1 = Guide("fv_things", new DmMySqlFilteredView("fv_my_things", "title <> 'x'"));
        await FilteredViewMigrator(v1).MigrateAsync(db);
        await db.ExecuteAsync("INSERT INTO fv_things (id, title) VALUES (1, 'a'), (2, 'x')");

        // A new column is in the view, also without permission to change the condition
        var v2 = Guide("fv_things", new DmMySqlFilteredView("fv_my_things", "title <> 'x'"));
        v2.Columns.Add(new DmColumn(null, "fv_things", "extra", typeof(int), isNullable: true));
        var reconciled = await db.ReconcileTableAsync(v2);
        Assert.Equal("columns", Assert.Single(reconciled.ProviderElementChanges).Description);
        Assert.Null(await db.ExecuteScalarAsync<int?>("SELECT extra FROM fv_my_things WHERE id = 1"));

        // The table, the column and the view get other names
        var v3 = Guide("fv_things2", new DmMySqlFilteredView("fv_my_things2", "headline <> 'x'", previousNames: ["fv_my_things"]));
        v3.PreviousNames = ["fv_things"];
        var headline = v3.Columns.Single(c => c.ColumnName == "title");
        headline.ColumnName = "headline";
        headline.PreviousNames = ["title"];
        v3.Columns.Add(new DmColumn(null, "fv_things2", "extra", typeof(int), isNullable: true));
        var migrated = await FilteredViewMigrator(v3).MigrateAsync(db);
        Assert.True(migrated.IsComplete);
        Assert.Equal(
            [DmProviderElementChangeType.Renamed, DmProviderElementChangeType.Changed],
            migrated.Tables[0].Reconciliation!.ProviderElementChanges.Select(c => c.ChangeType)
        );
        Assert.Equal(["a"], await db.QueryAsync<string>("SELECT headline FROM fv_my_things2"));
        Assert.False(await db.DoesViewExistAsync(null, "fv_my_things"));

        // Only the name of the view
        var v4 = Guide("fv_things2", new DmMySqlFilteredView("fv_mine", "headline <> 'x'", previousNames: ["fv_my_things2"]));
        v4.Columns.Clear();
        v4.Columns.AddRange(v3.Columns);
        var renamed = await db.ReconcileTableAsync(v4);
        Assert.Equal([DmProviderElementChangeType.Renamed], renamed.ProviderElementChanges.Select(c => c.ChangeType));
        Assert.Equal(["a"], await db.QueryAsync<string>("SELECT headline FROM fv_mine"));

        // Undeclared, it is reported. Declared as dropped, it goes away.
        v4.ProviderElements.Clear();
        v4.ProviderElements.Add(new DmMySqlGrant("fv_app", DmMySqlTablePrivileges.Select));
        Assert.Equal("fv_mine", Assert.Single((await db.ReconcileTableAsync(v4)).Drift).Name);
        v4.ProviderElements.Add(new DmMySqlDroppedFilteredView("fv_mine"));
        Assert.Single((await db.ReconcileTableAsync(v4)).Drift);
        Assert.Single((await db.ReconcileTableAsync(v4, applyDrops: true)).ProviderElementChanges);
        Assert.False(await db.DoesViewExistAsync(null, "fv_mine"));

        // The view of another table is not taken over
        await FilteredViewMigrator(Guide("fv_a", new DmMySqlFilteredView("fv_shared", Org))).MigrateAsync(db);
        var second = FilteredViewMigrator(Guide("fv_b", new DmMySqlFilteredView("fv_shared", Org)));
        await Assert.ThrowsAsync<InvalidOperationException>(() => second.MigrateAsync(db));

        // A dropped table takes its views along
        await FilteredViewMigrator().DropTable(null, "fv_a").MigrateAsync(db);
        Assert.False(await db.DoesViewExistAsync(null, "fv_shared"));
    }

    [Fact]
    public async Task Filtered_view_methods_work_one_by_one_Async()
    {
        using var db = await OpenFilteredViewDatabaseAsync();
        await db.CreateTableIfNotExistsAsync(Guide("fv_methods"));
        var my = db.MySql();
        Assert.True(await my.CreateFilteredViewIfNotExistsAsync(null, "fv_methods", "fv_one", Org));
        Assert.False(await my.CreateFilteredViewIfNotExistsAsync(null, "fv_methods", new DmMySqlFilteredView("fv_one", Org)));
        Assert.True(await my.AlterFilteredViewIfExistsAsync(null, "fv_methods", new DmMySqlFilteredView("fv_one", "id > 1", false)));
        Assert.False(await my.AlterFilteredViewIfExistsAsync(null, "fv_methods", new DmMySqlFilteredView("fv_two", "id > 1")));
        var view = await my.GetFilteredViewAsync(null, "fv_methods", "fv_one");
        Assert.Equal(("id > 1", false), (view!.Where, view.CheckWrites));
        Assert.True(await my.RenameFilteredViewIfExistsAsync(null, "fv_methods", "fv_one", "fv_two"));
        Assert.False(await my.RenameFilteredViewIfExistsAsync(null, "fv_methods", "fv_one", "fv_two"));

        // Views that are not filtered views are left alone
        await db.CreateViewIfNotExistsAsync(null, "fv_plain", "SELECT id FROM fv_methods");
        Assert.Equal(["fv_two"], await my.GetFilteredViewNamesAsync(null, "fv_methods"));
        Assert.Empty(await my.GetFilteredViewNamesAsync(null, "fv_methods", "x*"));
        Assert.False(await my.DropFilteredViewIfExistsAsync(null, "fv_methods", "fv_plain"));
        Assert.True(await my.DropFilteredViewIfExistsAsync(null, "fv_methods", "fv_two"));
        Assert.False(await my.DropFilteredViewIfExistsAsync(null, "fv_methods", "fv_two"));
        await Assert.ThrowsAsync<InvalidOperationException>(() => my.CreateFilteredViewIfNotExistsAsync(null, "fv_none", "v", Org));

        const DmMySqlTablePrivileges readAndAdd = DmMySqlTablePrivileges.Select | DmMySqlTablePrivileges.Insert;
        Assert.True(await my.GrantAsync(null, "fv_methods", "fv_app", readAndAdd));
        Assert.False(await my.GrantAsync(null, "fv_methods", "fv_app@%", DmMySqlTablePrivileges.Insert));
        Assert.True(await my.DoesGrantExistAsync(null, "fv_methods", "fv_app", readAndAdd));
        Assert.True(await my.RevokeAsync(null, "fv_methods", "fv_app", DmMySqlTablePrivileges.Insert));
        Assert.False(await my.RevokeAsync(null, "fv_methods", "fv_app", DmMySqlTablePrivileges.Insert));
        Assert.Equal(DmMySqlTablePrivileges.Select, (await my.GetGrantAsync(null, "fv_methods", "fv_app"))!.Privileges);
        Assert.Single(await my.GetGrantsAsync(null, "fv_methods"));
        await db.DropViewIfExistsAsync(null, "fv_plain");
    }

    [Fact]
    public async Task Session_value_functions_have_the_standard_methods_Async()
    {
        using var db = await OpenFilteredViewDatabaseAsync();
        var my = db.MySql();
        (Type Type, object Value)[] types =
        [
            (typeof(Guid), Guid.Parse(Org1)),
            (typeof(string), "a,b"),
            (typeof(short), (short)-3),
            (typeof(int), 42),
            (typeof(long), long.MaxValue),
            (typeof(decimal), 12.5m),
            (typeof(DateOnly), new DateOnly(2026, 12, 28)),
        ];
        foreach (var (type, value) in types)
        {
            Assert.True(await my.CreateSessionValueFunctionIfNotExistsAsync(null, "fv_value", "app.fv_value", type));
            Assert.Null(await db.ExecuteScalarAsync<string>("SELECT fv_value()"));
            await DmSession.SetAsync(db, new Dictionary<string, object?> { ["app.fv_value"] = value });
            var text = value is DateOnly date ? date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) : Convert.ToString(value, CultureInfo.InvariantCulture);
            Assert.Equal(1, await db.ExecuteScalarAsync<int>("SELECT fv_value() = @text", new { text }));
            var function = await my.GetSessionValueFunctionAsync(null, "fv_value");
            Assert.Equal("app.fv_value", function!.SessionValueName);
            Assert.True(await my.DropSessionValueFunctionIfExistsAsync(null, "fv_value"));

            // What was read can be created again
            Assert.True(await my.CreateSessionValueFunctionIfNotExistsAsync(function));
            Assert.Equal(function.SqlType, (await my.GetSessionValueFunctionAsync(null, "fv_value"))!.SqlType);
            Assert.True(await my.DropSessionValueFunctionIfExistsAsync(null, "fv_value"));
            await DmSession.SetAsync(db, new Dictionary<string, object?> { ["app.fv_value"] = null });
        }

        Assert.False(await my.CreateSessionValueFunctionIfNotExistsAsync(null, "fv_org_id", "x", typeof(int)));
        Assert.Contains("fv_org_id", await my.GetSessionValueFunctionNamesAsync(null, "fv*"));
        Assert.True(await my.RenameSessionValueFunctionIfExistsAsync(null, "fv_org_id", "fv_org_id2"));
        Assert.False(await my.DoesSessionValueFunctionExistAsync(null, "fv_org_id"));
        await Assert.ThrowsAsync<InvalidOperationException>(() => my.RenameSessionValueFunctionIfExistsAsync(null, "fv_org_id2", "fv_org_ids"));
        await Assert.ThrowsAsync<ArgumentException>(() => my.CreateSessionValueFunctionIfNotExistsAsync(null, "f", "a; b", typeof(int)));
        await Assert.ThrowsAsync<ArgumentException>(() => my.CreateSessionValueFunctionIfNotExistsAsync(null, "f", "a", typeof(byte[])));
        await my.DropSessionValueFunctionIfExistsAsync(null, "fv_org_id2");
    }

    [Fact]
    public async Task Users_have_the_standard_methods_Async()
    {
        using var db = await OpenFilteredViewDatabaseAsync();
        var my = db.MySql();
        foreach (var name in new[] { "fv U`ser", "fv_user2", "fv_user2@10.%", "fv@x.com@%", "fv@x.com" })
        {
            await my.DropUserIfExistsAsync(name);
        }

        await Assert.ThrowsAsync<ArgumentException>(() => my.CreateUserIfNotExistsAsync(new DmMySqlUser("fv_user2")));
        Assert.True(await my.CreateUserIfNotExistsAsync("fv U`ser", AppPassword));
        Assert.False(await my.CreateUserIfNotExistsAsync("fv U`ser@%", AppPassword));
        using (await ConnectAsync("fv U`ser", AppPassword, database: null)) { }
        Assert.True(await my.CreateUserIfNotExistsAsync("fv_user2@10.%", AppPassword, isLocked: true));
        Assert.True((await my.GetUserAsync("fv_user2@10.%"))!.IsLocked);
        Assert.Equal(["fv U`ser", "fv_user2@10.%"], (await my.GetUserNamesAsync("fv*")).Where(n => n != "fv_app"));
        Assert.DoesNotContain(await my.GetUserNamesAsync(), n => n.StartsWith("mysql.", StringComparison.Ordinal) || n.StartsWith("mariadb.", StringComparison.Ordinal));

        Assert.True(await my.RenameUserIfExistsAsync("fv U`ser", "fv_user2"));
        Assert.False(await my.RenameUserIfExistsAsync("fv U`ser", "fv_user2"));

        // Without a password, the user keeps the one it has
        Assert.True(await my.AlterUserIfExistsAsync(new DmMySqlUser("fv_user2", isLocked: true)));
        await Assert.ThrowsAnyAsync<DbException>(() => ConnectAsync("fv_user2", AppPassword, database: null));
        Assert.True(await my.AlterUserIfExistsAsync(new DmMySqlUser("fv_user2")));
        using (await ConnectAsync("fv_user2", AppPassword, database: null)) { }
        Assert.True(await my.AlterUserIfExistsAsync(new DmMySqlUser("fv_user2", "Other-1")));
        using (await ConnectAsync("fv_user2", "Other-1", database: null)) { }
        Assert.False(await my.AlterUserIfExistsAsync(new DmMySqlUser("fv_none")));
        Assert.True(await my.DropUserIfExistsAsync("fv_user2"));
        Assert.True(await my.DoesUserExistAsync("fv_user2@10.%"));
        Assert.True(await my.DropUserIfExistsAsync("fv_user2@10.%"));
        Assert.False(await my.DropUserIfExistsAsync("fv_user2@10.%"));

        // A name with an @ is not taken for a name and a host
        Assert.True(await my.CreateUserIfNotExistsAsync("fv@x.com@%", AppPassword));
        using (await ConnectAsync("fv@x.com", AppPassword, database: null)) { }
        Assert.Contains("fv@x.com@%", await my.GetUserNamesAsync("fv*"));
        Assert.False(await my.DoesUserExistAsync("fv@x.com"));
        await db.CreateTableIfNotExistsAsync(Guide("fv_mail", new DmMySqlGrant("fv@x.com@%", DmMySqlTablePrivileges.Select)));
        Assert.True(await my.DoesGrantExistAsync(null, "fv_mail", "fv@x.com@%", DmMySqlTablePrivileges.Select));
        Assert.True(await my.DropUserIfExistsAsync("fv@x.com@%"));
    }

    [Fact]
    public async Task Roles_have_the_standard_methods_Async()
    {
        using var db = await OpenFilteredViewDatabaseAsync();
        var my = db.MySql();
        var version = await db.ExecuteScalarAsync<string>("SELECT VERSION()");
        if (version!.StartsWith("5.", StringComparison.Ordinal))
        {
            await Assert.ThrowsAsync<NotSupportedException>(() => my.CreateRoleIfNotExistsAsync("fv_role"));
            Assert.Empty(await my.GetRolesAsync());
            Assert.False(await my.DropRoleIfExistsAsync("fv_role"));
            Assert.Empty(await my.GetRoleMemberNamesAsync("fv_role"));
            await Assert.ThrowsAsync<NotSupportedException>(() => my.AddRoleMemberIfNotExistsAsync("fv_role", "fv_app"));
            Assert.False(await my.RemoveRoleMemberIfExistsAsync("fv_role", "fv_app"));
            return;
        }

        foreach (var name in new[] { "fv_role", "fv role2", "fv_role3" })
        {
            await my.DropRoleIfExistsAsync(name);
        }

        Assert.True(await my.CreateRoleIfNotExistsAsync("fv_role"));
        Assert.False(await my.CreateRoleIfNotExistsAsync(new DmMySqlRole("fv_role")));
        Assert.True(await my.CreateRoleIfNotExistsAsync("fv role2"));
        Assert.Equal(["fv role2", "fv_role"], (await my.GetRoleNamesAsync("fv*")).Order(StringComparer.Ordinal));
        Assert.DoesNotContain("fv_role", await my.GetUserNamesAsync());
        Assert.DoesNotContain("fv_app", await my.GetRoleNamesAsync());
        if (version.Contains("MariaDB", StringComparison.Ordinal))
        {
            await Assert.ThrowsAsync<NotSupportedException>(() => my.RenameRoleIfExistsAsync("fv role2", "fv_role3"));
        }
        else
        {
            Assert.True(await my.RenameRoleIfExistsAsync("fv role2", "fv_role3"));
            Assert.True(await my.RenameRoleIfExistsAsync("fv_role3", "fv role2"));
        }

        // The model gives permissions to a role, and its member reads through the view
        var model = Guide(
            "fv_projects",
            new DmMySqlFilteredView("fv_my_projects", "1 = 1"),
            new DmMySqlGrant("fv_role", DmMySqlTablePrivileges.Select, "fv_my_projects")
        );
        await FilteredViewMigrator(model).MigrateAsync(db);
        Assert.False((await FilteredViewMigrator(model).MigrateAsync(db, force: true)).Tables[0].Reconciliation!.Changed);
        Assert.True(await my.AddRoleMemberIfNotExistsAsync("fv_role", "fv_app"));
        Assert.False(await my.AddRoleMemberIfNotExistsAsync("fv_role", "fv_app"));
        using (var app = await ConnectAsync("fv_app", AppPassword, database: null))
        {
            await app.ExecuteScalarAsync<int>($"SELECT COUNT(*) FROM `{db.Database}`.fv_my_projects");
        }

        if (version.Contains("MariaDB", StringComparison.Ordinal))
        {
            var error = await Assert.ThrowsAsync<InvalidOperationException>(() => my.AddRoleMemberIfNotExistsAsync("fv role2", "fv_app"));
            Assert.Contains("fv_role", error.Message, StringComparison.Ordinal);
            Assert.False(await my.DoesRoleMemberExistAsync("fv role2", "fv_app"));
        }
        else
        {
            // The other default roles stay, also one that has a host
            await db.ExecuteAsync(
                "DROP ROLE IF EXISTS fv_local@localhost; CREATE ROLE fv_local@localhost; GRANT fv_local@localhost TO fv_app; "
                    + "SET DEFAULT ROLE fv_role, fv_local@localhost TO fv_app"
            );
            Assert.True(await my.AddRoleMemberIfNotExistsAsync("fv role2", "fv_app"));
            using var app = await ConnectAsync("fv_app", AppPassword, database: null);
            Assert.Equal(3, (await app.ExecuteScalarAsync<string>("SELECT CURRENT_ROLE()"))!.Split(',').Length);
            await db.ExecuteAsync("DROP ROLE fv_local@localhost");
            Assert.True(await my.RemoveRoleMemberIfExistsAsync("fv role2", "fv_app"));
        }

        Assert.True(await my.AddRoleMemberIfNotExistsAsync("fv role2", "fv_role"));
        Assert.Contains("fv_role", await my.GetRoleMemberNamesAsync("fv role2"));
        Assert.True(await my.RemoveRoleMemberIfExistsAsync("fv_role", "fv_app"));
        Assert.False(await my.RemoveRoleMemberIfExistsAsync("fv_role", "fv_app"));
        using (var app = await ConnectAsync("fv_app", AppPassword, database: null))
        {
            await Assert.ThrowsAnyAsync<DbException>(() => app.QueryAsync($"SELECT * FROM `{db.Database}`.fv_my_projects"));
        }

        Assert.True(await my.AddRoleMemberIfNotExistsAsync("fv role2", "fv_app", isDefault: false));
        Assert.True(await my.DropRoleIfExistsAsync("fv role2"));
        Assert.True(await my.DropRoleIfExistsAsync("fv_role"));
        Assert.False(await my.DropRoleIfExistsAsync("fv_role"));
    }

    [Theory]
    [InlineData("1 = 1); DROP TABLE x")]
    [InlineData("1 = 1 -- comment")]
    [InlineData("1 = 1 # comment")]
    [InlineData("1 = 1 /*! OR 1 = 1 */")]
    [InlineData("(1 = 1")]
    [InlineData("title = 'open")]
    [InlineData(@"title = 'a\' AND title <> ') OR 1 = 1 -- '")]
    [InlineData("`a'` = 1 OR `b'` = 1")]
    [InlineData("`(` = 1) UNION ALL SELECT 1 WHERE (1 = `)`")]
    [InlineData("1 = 1 WITH LOCAL CHECK OPTION; --")]
    public async Task A_condition_of_a_view_that_is_more_than_a_condition_is_refused_Async(string condition)
    {
        using var db = await OpenFilteredViewDatabaseAsync();
        await db.CreateTableIfNotExistsAsync(Guide("fv_refused"));
        await Assert.ThrowsAsync<ArgumentException>(() => db.MySql().CreateFilteredViewIfNotExistsAsync(null, "fv_refused", "fv_v", condition));
        Assert.False(await db.DoesViewExistAsync(null, "fv_v"));
    }

    [Fact]
    public async Task Contradictory_filtered_views_are_refused_Async()
    {
        using var db = await OpenFilteredViewDatabaseAsync();
        var v = new DmMySqlFilteredView("fv_v", Org);
        DmProviderElement[][] contradictions =
        [
            [v, new DmMySqlFilteredView("FV_V", Org)],
            [v, new DmMySqlDroppedFilteredView("fv_v")],
            [v, new DmMySqlFilteredView("fv_w", Org, previousNames: ["fv_v"])],
            [new DmMySqlFilteredView("fv_contra", Org)],
            [v, new DmMySqlGrant("fv_app", DmMySqlTablePrivileges.Select, "fv_typo")],
        ];
        foreach (var elements in contradictions)
        {
            await Assert.ThrowsAsync<InvalidOperationException>(() => FilteredViewMigrator(Guide("fv_contra", elements)).MigrateAsync(db));
        }

        Assert.Throws<ArgumentException>(() => new DmMySqlFilteredView("fv_v", " "));
        Assert.Throws<ArgumentException>(() => new DmMySqlFilteredView(new string('v', 65), Org));
    }

    /// <summary>
    /// Opens a connection as root, since MySQL lets only an administrator create functions and users, and removes what an
    /// earlier test left.
    /// </summary>
    private async Task<IDbConnection> OpenFilteredViewDatabaseAsync()
    {
        var db = await ConnectAsync("root", null);
        foreach (var view in await db.GetViewNamesAsync(null, "fv*"))
        {
            await db.DropViewIfExistsAsync(null, view);
        }

        foreach (var table in await db.GetTableNamesAsync(null, "fv*"))
        {
            await db.DropTableIfExistsAsync(null, table);
        }

        var my = db.MySql();
        await my.CreateSessionValueFunctionIfNotExistsAsync(null, "fv_org_id", "organization_id", typeof(Guid));
        await my.CreateSessionValueFunctionIfNotExistsAsync(null, "fv_org_ids", "organization_ids", typeof(string));

        // The user anew, because the server keeps permissions on tables and views that are gone
        await my.DropUserIfExistsAsync("fv_app");
        await my.CreateUserIfNotExistsAsync("fv_app", AppPassword);
        return db;
    }

    private async Task<IDbConnection> ConnectAsync(string user, string? password, string? database = "")
    {
        var settings = new MySqlConnectionStringBuilder(SessionConnectionString!)
        {
            UserID = user,
            AllowPublicKeyRetrieval = true,
            Pooling = false,
        };
        settings.Password = password ?? settings.Password;
        settings.Database = database is null ? string.Empty : settings.Database;
        var db = new MySqlConnection(settings.ConnectionString);
        await db.OpenAsync();
        return db;
    }

    private static DmMigrator FilteredViewMigrator(params DmTable[] tables)
    {
        var migrator = new DmMigrator(new DmMigrationOptions { TableStateTableName = "fv_ledger" });
        foreach (var table in tables)
        {
            migrator.AddTable(table);
        }

        return migrator;
    }

    private static DmTable Guide(string name, params DmProviderElement[] elements) =>
        new(
            null,
            name,
            [
                new DmColumn(null, name, "id", typeof(int), isPrimaryKey: true),
                new DmColumn(null, name, "organization_id", typeof(Guid), isNullable: true),
                new DmColumn(null, name, "order_id", typeof(int), isNullable: true),
                new DmColumn(null, name, "role", typeof(string), length: 20, isNullable: true),
                new DmColumn(null, name, "title", typeof(string), length: 50, isNullable: true),
            ]
        )
        {
            ProviderElements = [.. elements],
        };

    [DmTable(null, "fv_projects")]
    [DmMySqlFilteredView("fv_my_projects", Where = Org)]
    [DmMySqlGrant("fv_app", DmMySqlTablePrivileges.ReadWrite, On = "fv_my_projects")]
    public class FilteredProject
    {
        [DmColumn("id", isPrimaryKey: true, isAutoIncrement: true)]
        public int Id { get; set; }

        [DmColumn("organization_id")]
        public Guid OrganizationId { get; set; }

        [DmColumn("title", length: 50)]
        public string Title { get; set; } = string.Empty;
    }
}

using Dapper;
using MJCZone.DapperMatic.Migrations;
using MJCZone.DapperMatic.Models;

namespace MJCZone.DapperMatic.Tests;

public abstract partial class DatabaseMethodsTests
{
    /// <summary>
    /// The hooks' purpose: a view that stops PostgreSQL from lengthening a column is dropped before the change and
    /// created after it, in the same run, and only when a table changes.
    /// </summary>
    [Fact]
    protected virtual async Task Migrator_hooks_drop_a_view_and_create_it_again_Async()
    {
        using var db = await OpenConnectionAsync();
        await db.DropViewIfExistsAsync(null, "mg_hook_v");
        await ResetMigrationTablesAsync(db, "mg_ledger_hooks", "mg_hook_a", "mg_hook_b");

        var calls = new List<string>();
        DmMigrator WithHooks(params DmTable[] tables) =>
            Migrator("mg_ledger_hooks", null, tables)
                .BeforeChanges(async hook =>
                {
                    calls.Add($"before {hook.TableName}");
                    Assert.Null(hook.Reconciliation);
                    Assert.Equal(db.GetDbProviderType() == DbProviderType.MySql, hook.Transaction is null);
                    await hook.Connection.DropViewIfExistsAsync(hook.SchemaName, "mg_hook_v", hook.Transaction);
                })
                .AfterChanges(async hook =>
                {
                    calls.Add($"after {hook.TableName}");
                    Assert.NotNull(hook.Reconciliation);
                    await hook.Connection.CreateViewIfNotExistsAsync(
                        hook.SchemaName,
                        "mg_hook_v",
                        "SELECT id, name FROM mg_hook_a",
                        hook.Transaction
                    );
                });

        // Neither table exists yet, so there is no view to drop, and the view is created once both tables are.
        var a = MgTable("mg_hook_a", MgId("mg_hook_a"), MgText("mg_hook_a", "name"));
        var b = MgTable("mg_hook_b", MgId("mg_hook_b"));
        Assert.True((await WithHooks(a, b).MigrateAsync(db)).IsComplete);
        Assert.Equal(["before mg_hook_a", "before mg_hook_b", "after mg_hook_a", "after mg_hook_b"], calls);
        Assert.True(await db.DoesViewExistAsync(null, "mg_hook_v"));

        calls.Clear();
        await WithHooks(a, b).MigrateAsync(db);
        Assert.Empty(calls);

        // Only the changed table's hooks run, and the view does not stop the change.
        var longer = MgText("mg_hook_a", "name");
        longer.Length = 200;
        var a2 = MgTable("mg_hook_a", MgId("mg_hook_a"), longer);
        var changed = await WithHooks(a2, b).MigrateAsync(db);
        Assert.True(changed.IsComplete);
        Assert.Equal(["before mg_hook_a", "after mg_hook_a"], calls);
        Assert.True(await db.DoesViewExistAsync(null, "mg_hook_v"));

        await db.DropViewIfExistsAsync(null, "mg_hook_v");
        await ResetMigrationTablesAsync(db, "mg_ledger_hooks", "mg_hook_a", "mg_hook_b");
    }

    /// <summary>
    /// A hook that fails undoes the run where schema changes are transactional. On MySQL nothing is undone, so nothing
    /// may be recorded either, or the next run would skip the table and never call the hook again.
    /// </summary>
    [Fact]
    protected virtual async Task Migrator_calls_a_failed_hook_again_on_the_next_run_Async()
    {
        using var db = await OpenConnectionAsync();
        await db.DropViewIfExistsAsync(null, "mg_hookf_v");
        await ResetMigrationTablesAsync(db, "mg_ledger_hook_fail", "mg_hookf");

        const string definition = "SELECT id FROM mg_hookf";
        await Migrator("mg_ledger_hook_fail", null, MgTable("mg_hookf", MgId("mg_hookf"))).MigrateAsync(db);
        await db.CreateViewIfNotExistsAsync(null, "mg_hookf_v", definition);

        var v2 = MgTable("mg_hookf", MgId("mg_hookf"), MgText("mg_hookf", "note"));
        var fail = true;
        var migrator = Migrator("mg_ledger_hook_fail", null, v2)
            .BeforeChanges(hook => hook.Connection.DropViewIfExistsAsync(null, "mg_hookf_v", hook.Transaction))
            .AfterChanges(hook =>
                fail
                    ? throw new InvalidOperationException("hook failed")
                    : hook.Connection.CreateViewIfNotExistsAsync(null, "mg_hookf_v", definition, hook.Transaction)
            );

        await Assert.ThrowsAsync<InvalidOperationException>(() => migrator.MigrateAsync(db));
        var transactional = db.GetDbProviderType() != DbProviderType.MySql;
        Assert.Equal(transactional, await db.DoesViewExistAsync(null, "mg_hookf_v"));
        Assert.Equal(!transactional, await db.DoesColumnExistAsync(null, "mg_hookf", "note"));

        fail = false;
        Assert.True((await migrator.MigrateAsync(db)).IsComplete);
        Assert.True(await db.DoesViewExistAsync(null, "mg_hookf_v"));
        Assert.True(await db.DoesColumnExistAsync(null, "mg_hookf", "note"));

        await db.DropViewIfExistsAsync(null, "mg_hookf_v");
        await ResetMigrationTablesAsync(db, "mg_ledger_hook_fail", "mg_hookf");
    }

    /// <summary>
    /// SQL Server ends the transaction when it refuses to change a column that something is bound to, which failed the
    /// whole run. Such a change is blocked beforehand, and the other tables are migrated.
    /// </summary>
    [Fact]
    protected virtual async Task Sql_server_dependencies_block_a_change_instead_of_failing_the_run_Async()
    {
        using var db = await OpenConnectionAsync();
        if (db.GetDbProviderType() != DbProviderType.SqlServer)
        {
            Output.WriteLine("This test is about SQL Server.");
            return;
        }

        string[] tables = ["mg_dep", "mg_dep_other", "mg_dep_old", "mg_dep_new"];
        async Task CleanAsync()
        {
            await db.ExecuteAsync("DROP SECURITY POLICY IF EXISTS mg_dep_policy; DROP VIEW IF EXISTS mg_dep_v; DROP VIEW IF EXISTS mg_dep_old_v;");
            await db.ExecuteAsync("DROP FUNCTION IF EXISTS mg_dep_f;");
            await ResetMigrationTablesAsync(db, "mg_ledger_dep", tables);
        }

        await CleanAsync();

        DmColumn Money(int precision) =>
            new(null, "mg_dep", "counted", typeof(decimal), precision: precision, scale: 2, isNullable: true);
        DmColumn Text(string name, int length, params string[] previousNames) =>
            new(null, "mg_dep", name, typeof(string), length: length, isNullable: true) { PreviousNames = [.. previousNames] };

        var v1 = MgTable(
            "mg_dep",
            MgId("mg_dep"),
            Text("viewed", 50),
            Text("renamed", 50),
            Text("secured", 50),
            Text("computed_from", 50),
            Text("free", 50),
            Text("filtered", 50),
            Text("filtered_stats", 50),
            Money(10)
        );
        var oldName = MgTable("mg_dep_old", MgId("mg_dep_old"));
        await Migrator("mg_ledger_dep", null, v1, oldName).MigrateAsync(db);

        await db.ExecuteAsync("CREATE VIEW dbo.mg_dep_v WITH SCHEMABINDING AS SELECT id, viewed, renamed FROM dbo.mg_dep");
        await db.ExecuteAsync("CREATE VIEW dbo.mg_dep_old_v WITH SCHEMABINDING AS SELECT id FROM dbo.mg_dep_old");
        await db.ExecuteAsync(
            "CREATE FUNCTION dbo.mg_dep_f(@v nvarchar(50)) RETURNS TABLE WITH SCHEMABINDING AS RETURN SELECT 1 AS ok WHERE @v IS NULL OR @v <> N'x'"
        );
        await db.ExecuteAsync("CREATE SECURITY POLICY dbo.mg_dep_policy ADD FILTER PREDICATE dbo.mg_dep_f(secured) ON dbo.mg_dep");
        await db.ExecuteAsync("ALTER TABLE mg_dep ADD computed_col AS (computed_from + N'x')");
        await db.ExecuteAsync("CREATE STATISTICS mg_dep_stats ON mg_dep(counted)");

        // Extra indexes first, so that the filtered one's id is past the table's last column.
        for (var i = 1; i <= 10; i++)
        {
            await db.ExecuteAsync($"CREATE INDEX ix_mg_dep_extra{i} ON mg_dep(id)");
        }

        await db.ExecuteAsync("CREATE INDEX ix_mg_dep_filtered ON mg_dep(id) WHERE filtered IS NOT NULL");
        await db.ExecuteAsync("CREATE STATISTICS mg_dep_filtered_stats ON mg_dep(id) WHERE filtered_stats IS NOT NULL");

        // A filtered index does not stop its own table from being renamed.
        await db.ExecuteAsync("CREATE INDEX ix_mg_dep_old_filtered ON mg_dep_old(id) WHERE id > 5");

        var v2 = MgTable(
            "mg_dep",
            MgId("mg_dep"),
            Text("viewed", 100),
            Text("renamed_now", 50, "renamed"),
            Text("secured", 100),
            Text("computed_from", 100),
            Text("free", 100),
            Text("filtered", 100),
            Text("filtered_stats", 100),
            Money(12)
        );
        var newName = MgTable("mg_dep_new", MgId("mg_dep_new"));
        newName.PreviousNames = ["mg_dep_old"];
        var other = MgTable("mg_dep_other", MgId("mg_dep_other"));

        var result = await Migrator("mg_ledger_dep", null, v2, newName, other).MigrateAsync(db);
        Assert.Equal(["mg_dep", "mg_dep_new"], result.Pending.Select(t => t.State.Model.TableName));
        Assert.True(await db.DoesTableExistAsync(null, "mg_dep_other"));

        var reconciliation = result.Pending[0].Reconciliation!;
        Assert.Equal("free", Assert.Single(reconciliation.Altered).ColumnName);
        Assert.Empty(reconciliation.Applied);
        var blocked = reconciliation.Blocked.ToDictionary(x => x.Name, x => x.Note ?? string.Empty);
        Assert.Contains("view dbo.mg_dep_v", blocked["viewed"]);
        Assert.Contains("view dbo.mg_dep_v", blocked["renamed_now"]);
        Assert.Contains("security policy dbo.mg_dep_policy", blocked["secured"]);
        Assert.Contains("computed column computed_col", blocked["computed_from"]);
        Assert.Contains("statistics", blocked["counted"]);
        Assert.Contains("filtered index ix_mg_dep_filtered", blocked["filtered"]);
        Assert.Contains("filtered statistics mg_dep_filtered_stats", blocked["filtered_stats"]);
        Assert.EndsWith("used by view dbo.mg_dep_old_v", Assert.Single(result.Pending[1].Reconciliation!.Blocked).Note);

        // With everything that is bound to the tables out of the way, the same models go through.
        var fixedRun = await Migrator("mg_ledger_dep", null, v2, newName, other)
            .BeforeChanges(hook =>
                hook.TableName == "mg_dep"
                    ? hook.ExecuteAsync(
                        """
                        DROP SECURITY POLICY mg_dep_policy;
                        DROP VIEW mg_dep_v;
                        DROP VIEW mg_dep_old_v;
                        ALTER TABLE mg_dep DROP COLUMN computed_col;
                        DROP STATISTICS mg_dep.mg_dep_stats;
                        DROP STATISTICS mg_dep.mg_dep_filtered_stats;
                        DROP INDEX ix_mg_dep_filtered ON mg_dep;
                        """
                    )
                    : Task.CompletedTask
            )
            .MigrateAsync(db);
        Assert.True(fixedRun.IsComplete);
        Assert.True(await db.DoesColumnExistAsync(null, "mg_dep", "renamed_now"));
        Assert.False(await db.DoesColumnExistAsync(null, "mg_dep", "renamed"));

        await CleanAsync();
    }

    /// <summary>
    /// SQLite makes most changes by rebuilding the table, and deletes the old table's triggers with it.
    /// </summary>
    [Fact]
    protected virtual async Task Sqlite_keeps_a_tables_triggers_when_it_is_rebuilt_Async()
    {
        using var db = await OpenConnectionAsync();
        if (db.GetDbProviderType() != DbProviderType.Sqlite)
        {
            Output.WriteLine("This test is about SQLite.");
            return;
        }

        await db.DropTableIfExistsAsync(null, "trg_log");
        await db.DropTableIfExistsAsync(null, "trg_items");
        await db.CreateTableIfNotExistsAsync(
            MgTable("trg_items", MgId("trg_items"), MgText("trg_items", "name"), MgText("trg_items", "spare"))
        );
        await db.ExecuteAsync("CREATE TABLE trg_log (what TEXT)");
        await db.ExecuteAsync("INSERT INTO trg_items (id, name) VALUES (1, 'a')");
        await db.ExecuteAsync("CREATE TRIGGER trg_ins AFTER INSERT ON trg_items BEGIN INSERT INTO trg_log VALUES ('insert ' || new.name); END");
        await db.ExecuteAsync("CREATE TRIGGER trg_upd AFTER UPDATE OF name ON trg_items BEGIN INSERT INTO trg_log VALUES ('update ' || new.name); END");

        Task<IEnumerable<string>> LogAsync() => db.QueryAsync<string>("SELECT what FROM trg_log ORDER BY rowid");

        // Copying the rows into the rebuilt table does not fire them.
        Assert.True(await db.CreateColumnIfNotExistsAsync(MgText("trg_items", "extra")));
        Assert.Empty(await LogAsync());

        await db.ExecuteAsync("INSERT INTO trg_items (id, name) VALUES (2, 'b')");
        await db.ExecuteAsync("UPDATE trg_items SET name = 'c' WHERE id = 1");
        Assert.Equal(["insert b", "update c"], await LogAsync());

        // A column no trigger uses can be dropped; one a trigger uses cannot, because every write would then fail.
        Assert.True(await db.DropColumnIfExistsAsync(null, "trg_items", "spare"));
        await Assert.ThrowsAsync<InvalidOperationException>(() => db.DropColumnIfExistsAsync(null, "trg_items", "name"));
        Assert.True(await db.DoesColumnExistAsync(null, "trg_items", "name"));
        await db.ExecuteAsync("UPDATE trg_items SET name = 'd' WHERE id = 1");
        Assert.Equal(["insert b", "update c", "update d"], await LogAsync());

        // Refused in the caller's own transaction, the change leaves nothing behind for the caller to commit.
        using (var tx = db.BeginTransaction())
        {
            await db.ExecuteAsync("INSERT INTO trg_items (id, name) VALUES (3, 'kept')", transaction: tx);
            await Assert.ThrowsAsync<InvalidOperationException>(() => db.DropColumnIfExistsAsync(null, "trg_items", "name", tx));
            tx.Commit();
        }

        Assert.Equal("kept", await db.ExecuteScalarAsync<string>("SELECT name FROM trg_items WHERE id = 3"));
        Assert.Equal(0, await db.ExecuteScalarAsync<int>("SELECT COUNT(*) FROM sqlite_temp_master WHERE type = 'table'"));
        await db.ExecuteAsync("UPDATE trg_items SET name = 'e' WHERE id = 1");
        Assert.Equal(["insert b", "update c", "update d", "insert kept", "update e"], await LogAsync());

        await db.DropTableIfExistsAsync(null, "trg_items");
        await db.DropTableIfExistsAsync(null, "trg_log");
    }
}

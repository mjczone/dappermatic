using Dapper;
using MJCZone.DapperMatic.Migrations;
using MJCZone.DapperMatic.Models;

namespace MJCZone.DapperMatic.Tests.ProviderDDLTests;

public abstract partial class PostgreSqlDatabaseMethodsTests<TDatabaseFixture>
{
    private const DmPostgreSqlTriggerTiming After = DmPostgreSqlTriggerTiming.After;
    private const DmPostgreSqlTriggerTiming Before = DmPostgreSqlTriggerTiming.Before;
    private const DmPostgreSqlTriggerEvents Update = DmPostgreSqlTriggerEvents.Update;

    private static DmTable TriggerTable(string name, params DmProviderElement[] elements) =>
        new(
            null,
            name,
            [
                new DmColumn(null, name, "id", typeof(int), isPrimaryKey: true),
                new DmColumn(null, name, "name", typeof(string), length: 50, isNullable: true),
                new DmColumn(null, name, "kind", typeof(string), length: 20, isNullable: true),
            ]
        )
        {
            ProviderElements = [.. elements],
        };

    [Fact]
    protected virtual async Task Every_option_of_a_trigger_comes_back_from_the_database_Async()
    {
        using var db = await OpenConnectionAsync();
        await ResetTriggerTablesAsync(db);
        await db.DropTableIfExistsAsync(null, "tg_all");
        await db.ExecuteAsync(
            """
            CREATE SCHEMA IF NOT EXISTS tg_app;
            CREATE OR REPLACE FUNCTION tg_app."Log it"() RETURNS trigger LANGUAGE plpgsql AS
            $$ begin insert into public.tr_audit (order_id, note) values (new.id, tg_argv[0] || tg_argv[1]); return null; end $$
            """
        );
        const string log = "insert into tr_audit (order_id, note) values";
        DmPostgreSqlTrigger[] triggers =
        [
            new("t01_change", Before, DmPostgreSqlTriggerEvents.Insert | Update, "new.name := trim(new.name); return new"),
            new("t02_declare", Before, Update, "declare x text := 'it''s $dm$';\nbegin\n  new.kind := x;\n  return new;\nend"),
            new("t03_when", After, Update, $"{log} (new.id, 'when') -- why", when: "length(old.name) = 1 AND new.kind <> ')'", updateOf: ["kind", "NAME"]),
            new("t04_function", After, Update, function: "tg_app.\"Log it\"", arguments: ["it's, ", "(b)"]),
            new("t05_statement", After, Update, $"{log} ((select count(*) from old_rows o join new_rows using (id)), 'rows')", forEachStatement: true, oldTable: "old_rows", newTable: "new_rows"),
            new("t06_constraint", After, Update, $"{log} (new.id, 'later')", isConstraint: true, isDeferrable: true, isInitiallyDeferred: true),
            new("t07_owner", After, Update, $"{log} (new.id, current_setting('search_path'))", isSecurityDefiner: true),
            new("t08_disabled", After, Update, $"{log} (new.id, 'never')", isEnabled: false),
            new("t09_truncate", After, DmPostgreSqlTriggerEvents.Truncate | DmPostgreSqlTriggerEvents.Delete, $"{log} (0, tg_op)", forEachStatement: true),
            new("t10_" + new string('x', 59), After, Update, $"{log} (new.id, 'long')"),
        ];
        var table = TriggerTable("tg_all", triggers);
        Assert.True(await db.CreateTableIfNotExistsAsync(table));
        var read = await AssertCreatesTheSameAgainAsync(db, null, "tg_all");
        Assert.Equal(triggers.Select(t => t.Name), read.ProviderElements.OfType<DmPostgreSqlTrigger>().Select(t => t.Name));
        var plan = await db.GetTableReconciliationPlanAsync(table, applySafeAlterations: true);
        Assert.False(plan.HasChanges, string.Join("; ", plan.ProviderElementChanges));
        Assert.Empty(plan.Drift);

        await db.ExecuteAsync("INSERT INTO tg_all VALUES (1, ' a ', 'k'), (2, 'b', 'k')");
        Assert.Equal("a", await db.ExecuteScalarAsync<string>("SELECT name FROM tg_all WHERE id = 1"));
        await db.ExecuteAsync("UPDATE tg_all SET kind = 'z' WHERE id = 1");
        Assert.Equal("it's $dm$", await db.ExecuteScalarAsync<string>("SELECT kind FROM tg_all WHERE id = 1"));
        await db.ExecuteAsync("TRUNCATE tg_all");
        var notes = await GetNotesAsync(db);
        Assert.Equal(["TRUNCATE", "it's, (b)", "later", "long", "public, pg_temp", "rows", "when"], notes.Order(StringComparer.Ordinal));

        // Every single difference is seen
        foreach (
            var other in new DmPostgreSqlTrigger[]
            {
                new("t03_when", After, Update, $"{log} (new.id, 'when') -- why", when: "length(old.name) = 2 AND new.kind <> ')'", updateOf: ["kind", "name"]),
                new("t03_when", After, Update, $"{log} (new.id, 'when') -- why", when: "length(old.name) = 1 AND new.kind <> ')'", updateOf: ["kind"]),
                new("t04_function", After, Update, function: "tg_app.\"Log it\"", arguments: ["it's, (b)"]),
                new("t06_constraint", After, Update, $"{log} (new.id, 'later')", isConstraint: true, isDeferrable: true),
                new("t07_owner", After, Update, $"{log} (new.id, current_setting('search_path'))"),
                new("t08_disabled", After, Update, $"{log} (new.id, 'never')"),
            }
        )
        {
            var changed = TriggerTable("tg_all", [.. triggers.Where(t => t.Name != other.Name), other]);
            var change = Assert.Single((await db.ReconcileTableAsync(changed, applySafeAlterations: true)).ProviderElementChanges);
            Assert.Equal(other.Name, change.Name);
            Assert.False((await db.GetTableReconciliationPlanAsync(changed, applySafeAlterations: true)).HasChanges);
            Assert.Single((await db.ReconcileTableAsync(table, applySafeAlterations: true)).ProviderElementChanges);
        }

        // The functions go with the table, and one of the application stays
        await db.DropTableIfExistsAsync(null, "tg_all");
        Assert.Equal(0, await db.ExecuteScalarAsync<int>("SELECT count(*) FROM pg_proc WHERE proname LIKE 'tg_all%'"));
        await db.ExecuteAsync("DROP SCHEMA tg_app CASCADE");
    }

    [Fact]
    protected virtual async Task A_trigger_follows_its_table_to_another_name_Async()
    {
        using var db = await OpenConnectionAsync();
        await ResetTriggerTablesAsync(db);
        foreach (var name in new[] { "tg_old", "tg_new" })
        {
            await db.DropTableIfExistsAsync(null, name);
        }

        var trigger = new DmPostgreSqlTrigger("log", After, Update, "insert into tr_audit (order_id, note) values (new.id, 'x')");
        DmMigrator Migrator(params DmTable[] tables)
        {
            var migrator = new DmMigrator(new DmMigrationOptions { TableStateTableName = "tr_ledger" });
            foreach (var table in tables)
            {
                migrator.AddTable(table);
            }

            return migrator;
        }

        await Migrator(TriggerTable("tg_old", trigger)).MigrateAsync(db);

        // Another table can have the old name right away
        var renamed = TriggerTable(
            "tg_new",
            new DmPostgreSqlTrigger("log2", After, Update, "insert into tr_audit (order_id, note) values (new.id, 'x')", previousNames: ["log"])
        );
        renamed.PreviousNames = ["tg_old"];
        Assert.True((await Migrator(renamed).MigrateAsync(db)).IsComplete);
        Assert.Equal(
            ["tg_new__log2"],
            await db.QueryAsync<string>("SELECT proname::text FROM pg_proc WHERE proname LIKE 'tg\\_%\\_log%'")
        );
        await db.ExecuteAsync("INSERT INTO tg_new (id) VALUES (1); UPDATE tg_new SET name = 'a'");
        Assert.Equal(["x"], await GetNotesAsync(db));
        await db.DropTableIfExistsAsync(null, "tg_new");
    }

    [Fact]
    protected virtual async Task A_trigger_with_a_firing_mode_is_not_replaced_Async()
    {
        using var db = await OpenConnectionAsync();
        await ResetTriggerTablesAsync(db);
        await db.DropTableIfExistsAsync(null, "tg_mode");
        await db.CreateTableIfNotExistsAsync(TriggerTable("tg_mode", new DmPostgreSqlTrigger("log", After, Update, "perform 1")));
        await db.ExecuteAsync("ALTER TABLE tg_mode ENABLE ALWAYS TRIGGER log");
        var changed = new DmPostgreSqlTrigger("log", After, Update, "perform 2");
        var plan = await db.GetTableReconciliationPlanAsync(TriggerTable("tg_mode", changed), applySafeAlterations: true);
        Assert.Empty(plan.ProviderElementChanges);
        Assert.Contains("ENABLE ALWAYS", Assert.Single(plan.Drift).Description, StringComparison.Ordinal);
        await Assert.ThrowsAsync<InvalidOperationException>(() => db.PostgreSql().AlterTriggerIfExistsAsync(null, "tg_mode", changed));

        // PostgreSQL itself renames it, so that loses nothing
        Assert.True(await db.PostgreSql().RenameTriggerIfExistsAsync(null, "tg_mode", "log", "log2"));
        Assert.Equal("A", await db.ExecuteScalarAsync<string>("SELECT tgenabled::text FROM pg_trigger WHERE tgname = 'log2'"));
        await db.DropTableIfExistsAsync(null, "tg_mode");
    }

    [Fact]
    protected virtual async Task Names_and_columns_in_a_trigger_are_understood_Async()
    {
        using var db = await OpenConnectionAsync();
        await ResetTriggerTablesAsync(db);
        await db.DropTableIfExistsAsync(null, "tg_rows");
        var trigger = new DmPostgreSqlTrigger(
            "log",
            After,
            Update,
            "INSERT INTO tr_audit (order_id, note) SELECT id, name FROM NewRows",
            forEachStatement: true,
            newTable: "NewRows"
        );
        await db.CreateTableIfNotExistsAsync(TriggerTable("tg_rows", trigger));
        Assert.False((await db.GetTableReconciliationPlanAsync(TriggerTable("tg_rows", trigger), applySafeAlterations: true)).HasChanges);

        // The trigger is not in this model, so the column that it reads from the new rows stays
        var changed = TriggerTable("tg_rows");
        changed.Columns.RemoveAll(c => c.ColumnName == "name");
        changed.DroppedColumns = ["name"];
        var plan = await db.GetTableReconciliationPlanAsync(changed, applyDrops: true);
        Assert.Empty(plan.Drops);
        Assert.Contains("log", Assert.Single(plan.Blocked).Note);
        Assert.Throws<ArgumentException>(() => new DmPostgreSqlTrigger("log", After, Update, function: "f", isSecurityDefiner: true));

        // One of PostgreSQL's own functions
        var own = new DmPostgreSqlTrigger("same", DmPostgreSqlTriggerTiming.Before, Update, function: "pg_catalog.suppress_redundant_updates_trigger");
        Assert.True(await db.PostgreSql().CreateTriggerIfNotExistsAsync(null, "tg_rows", own));
        await db.DropTableIfExistsAsync(null, "tg_rows");
    }

    [Fact]
    protected virtual async Task A_trigger_that_is_created_again_loses_nothing_Async()
    {
        using var db = await OpenConnectionAsync();
        await ResetTriggerTablesAsync(db);
        await db.ExecuteAsync("DROP TABLE IF EXISTS tg_kept, tg_kept2 CASCADE; DROP FUNCTION IF EXISTS tg_kept__log(), tg_kept__log2(), tg_kept2__log3()");
        DmPostgreSqlTrigger Log(string name, string note, params string[] previous) =>
            new(name, After, Update, $"insert into tr_audit (order_id, note) values (new.id, '{note}')", updateOf: ["name"], previousNames: previous);
        await db.CreateTableIfNotExistsAsync(TriggerTable("tg_kept", Log("log", "a")));
        await db.ExecuteAsync(
            """
            DROP ROLE IF EXISTS tg_owner; CREATE ROLE tg_owner; GRANT ALL ON SCHEMA public TO tg_owner;
            COMMENT ON TRIGGER log ON tg_kept IS E'it''s \\ ours'; COMMENT ON FUNCTION tg_kept__log() IS 'the function';
            REVOKE ALL ON FUNCTION tg_kept__log() FROM PUBLIC; GRANT EXECUTE ON FUNCTION tg_kept__log() TO pg_monitor;
            ALTER FUNCTION tg_kept__log() OWNER TO tg_owner
            """
        );
        async Task AssertSameAsync(string table, string trigger, string note)
        {
            var function = $"{table}__{trigger}";
            Assert.Equal([function], await db.QueryAsync<string>("SELECT proname::text FROM pg_proc WHERE proname LIKE 'tg\\_kept%'"));
            Assert.Equal("tg_owner", await db.ExecuteScalarAsync<string>($"SELECT pg_get_userbyid(proowner)::text FROM pg_proc WHERE proname = '{function}'"));
            Assert.Equal("the function", await db.ExecuteScalarAsync<string>($"SELECT obj_description('{function}()'::regprocedure)"));
            Assert.Equal(@"it's \ ours", await db.ExecuteScalarAsync<string>($"SELECT obj_description(oid, 'pg_trigger') FROM pg_trigger WHERE tgname = '{trigger}'"));
            Assert.True(await db.ExecuteScalarAsync<bool>($"SELECT has_function_privilege('pg_monitor', '{function}()', 'EXECUTE')"));
            Assert.False(await db.ExecuteScalarAsync<bool>($"SELECT has_function_privilege('pg_signal_backend', '{function}()', 'EXECUTE')"));
            await db.ExecuteAsync($"DELETE FROM tr_audit; DELETE FROM {table}; INSERT INTO {table} (id) VALUES (1); UPDATE {table} SET name = 'a'");
            Assert.Equal([note], await GetNotesAsync(db));
        }

        await AssertSameAsync("tg_kept", "log", "a");
        Assert.True(await db.PostgreSql().AlterTriggerIfExistsAsync(null, "tg_kept", Log("log", "b")));
        await AssertSameAsync("tg_kept", "log", "b");
        await db.ReconcileTableAsync(TriggerTable("tg_kept", Log("log2", "c", "log")), applySafeAlterations: true);
        await AssertSameAsync("tg_kept", "log2", "c");

        // It steps aside for the wider column, while the table and the trigger get other names
        var wider = TriggerTable("tg_kept2", Log("log3", "d", "log2"));
        wider.PreviousNames = ["tg_kept"];
        wider.Columns[1].Length = 100;
        await db.ReconcileTableAsync(wider, applySafeAlterations: true);
        await AssertSameAsync("tg_kept2", "log3", "d");
        wider.Columns[1].Length = 150;
        await db.DropTableIfExistsAsync(null, "tr_ledger");
        await new DmMigrator(new DmMigrationOptions { TableStateTableName = "tr_ledger" }).AddTable(wider).MigrateAsync(db);
        Assert.Equal(150, (await db.GetColumnAsync(null, "tg_kept2", "name"))!.Length);
        await AssertSameAsync("tg_kept2", "log3", "d");

        // A setting would be lost, so then the trigger is not replaced
        await db.ExecuteAsync("ALTER FUNCTION tg_kept2__log3() SET work_mem = '8MB'");
        var error = await Assert.ThrowsAsync<InvalidOperationException>(() => db.PostgreSql().AlterTriggerIfExistsAsync(null, "tg_kept2", Log("log3", "e")));
        Assert.Contains("work_mem", error.Message);

        // When the trigger calls another function, the old one goes
        await db.ExecuteAsync("ALTER FUNCTION tg_kept2__log3() RESET work_mem");
        var own = new DmPostgreSqlTrigger("log3", Before, Update, function: "pg_catalog.suppress_redundant_updates_trigger");
        Assert.True(await db.PostgreSql().AlterTriggerIfExistsAsync(null, "tg_kept2", own));
        Assert.Equal(0, await db.ExecuteScalarAsync<int>("SELECT count(*) FROM pg_proc WHERE proname LIKE 'tg\\_kept%'"));
        await db.DropTableIfExistsAsync(null, "tg_kept2");
        await db.DropTableIfExistsAsync(null, "tr_ledger");
        await db.ExecuteAsync("DROP OWNED BY tg_owner; DROP ROLE tg_owner");
    }

    [Fact]
    protected virtual async Task A_function_that_a_table_left_behind_does_not_stop_its_trigger_Async()
    {
        using var db = await OpenConnectionAsync();
        await ResetTriggerTablesAsync(db);
        await db.ExecuteAsync("DROP TABLE IF EXISTS tg_left, tg_left__b CASCADE; DROP FUNCTION IF EXISTS tg_left__b__c(), tg_left__own()");
        var trigger = new DmPostgreSqlTrigger("b__c", After, Update, "insert into tr_audit (order_id, note) values (new.id, 'x')");
        await db.CreateTableIfNotExistsAsync(TriggerTable("tg_left", trigger));
        await db.ExecuteAsync(
            """
            DROP TABLE tg_left; DROP ROLE IF EXISTS tg_other; CREATE ROLE tg_other;
            GRANT ALL ON SCHEMA public TO tg_other; ALTER FUNCTION tg_left__b__c() OWNER TO tg_other
            """
        );
        Assert.True(await db.CreateTableIfNotExistsAsync(TriggerTable("tg_left", trigger)));
        await db.ExecuteAsync("INSERT INTO tg_left (id) VALUES (1); UPDATE tg_left SET name = 'a'");
        Assert.Equal(["x"], await GetNotesAsync(db));

        // Its owner could change what the trigger does, so the new one does not belong to that role
        Assert.True(await db.ExecuteScalarAsync<bool>("SELECT pg_get_userbyid(proowner) = current_user FROM pg_proc WHERE proname = 'tg_left__b__c'"));
        await db.ExecuteAsync("DROP OWNED BY tg_other; DROP ROLE tg_other");

        // Nor does one stop a rename
        await db.PostgreSql().CreateTriggerIfNotExistsAsync(null, "tg_left", new DmPostgreSqlTrigger("d", After, Update, "perform 1"));
        await db.ExecuteAsync("DROP TRIGGER d ON tg_left");
        await db.PostgreSql().CreateTriggerIfNotExistsAsync(null, "tg_left", new DmPostgreSqlTrigger("e", After, Update, "perform 2"));
        Assert.True(await db.PostgreSql().RenameTriggerIfExistsAsync(null, "tg_left", "e", "d"));
        Assert.Contains("perform 2", await db.ExecuteScalarAsync<string>("SELECT prosrc FROM pg_proc WHERE proname = 'tg_left__d'"));
        Assert.True(await db.PostgreSql().DropTriggerIfExistsAsync(null, "tg_left", "d"));

        // Another trigger that would get the same function does not take it away from the first one
        var same = new DmPostgreSqlTrigger("c", After, Update, "perform 1");
        await Assert.ThrowsAsync<Npgsql.PostgresException>(() => db.CreateTableIfNotExistsAsync(TriggerTable("tg_left__b", same)));
        await db.ExecuteAsync("UPDATE tg_left SET name = 'b'");
        Assert.Equal(["x", "x"], await GetNotesAsync(db));

        // Nor is a function of the application replaced
        await db.ExecuteAsync("CREATE FUNCTION tg_left__own() RETURNS trigger LANGUAGE plpgsql AS 'begin return null; end'");
        await Assert.ThrowsAsync<Npgsql.PostgresException>(
            () => db.PostgreSql().CreateTriggerIfNotExistsAsync(null, "tg_left", new DmPostgreSqlTrigger("own", After, Update, "perform 1"))
        );
        await db.DropTableIfExistsAsync(null, "tg_left");
        await db.ExecuteAsync("DROP FUNCTION tg_left__own()");
    }
}

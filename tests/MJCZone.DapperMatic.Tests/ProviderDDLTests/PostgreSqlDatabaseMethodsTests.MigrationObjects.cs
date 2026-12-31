using Dapper;
using MJCZone.DapperMatic.Migrations;
using MJCZone.DapperMatic.Models;

namespace MJCZone.DapperMatic.Tests.ProviderDDLTests;

public abstract partial class PostgreSqlDatabaseMethodsTests<TDatabaseFixture>
{
    private static DmMigrator CreateObjectMigrator() => new(new DmMigrationOptions { TableStateTableName = "obp_ledger" });

    private static DmTable CreateObjectTable(int length, params string[] droppedColumns) =>
        new(
            null,
            "obp_items",
            [
                new DmColumn(null, "obp_items", "id", typeof(int), isPrimaryKey: true),
                new DmColumn(null, "obp_items", "name", typeof(string), length: length),
                .. droppedColumns.Length == 0 ? new[] { new DmColumn(null, "obp_items", "old", typeof(int), isNullable: true) } : [],
            ]
        )
        {
            DroppedColumns = [.. droppedColumns],
        };

    private static async Task ResetObjectTablesAsync(System.Data.IDbConnection db) =>
        await db.ExecuteAsync(
            "DROP MATERIALIZED VIEW IF EXISTS obp_stored CASCADE; DROP TABLE IF EXISTS obp_items, obp_gone, obp_ledger CASCADE; "
                + "DROP FUNCTION IF EXISTS obp_name(int), obp_name(text), obp_rows()"
        );

    [Fact]
    protected virtual async Task Views_keep_what_the_model_does_not_have_when_they_step_aside_Async()
    {
        using var db = await OpenConnectionAsync();
        await ResetObjectTablesAsync(db);
        var stored = new DmPostgreSqlMaterializedView(
            null,
            "obp_stored",
            "SELECT id, name FROM obp_items",
            [new DmIndex("ix_obp_stored_id", [new("id")], isUnique: true)]
        );
        DmMigrator With(DmTable table) =>
            CreateObjectMigrator()
                .AddTable(table)
                .AddView(new DmView(null, "obp_top", "SELECT name FROM obp_stored"))
                .AddMaterializedView(stored)
                .AddView(new DmView(null, "obp_plain", "SELECT id, name FROM obp_items"));
        var result = await With(CreateObjectTable(50)).MigrateAsync(db);
        Assert.True(result.IsComplete, string.Join("; ", result.Objects));

        await db.ExecuteAsync(
            """
            GRANT SELECT ON obp_plain TO PUBLIC; GRANT SELECT ON obp_stored TO PUBLIC;
            ALTER VIEW obp_plain SET (security_barrier = true); COMMENT ON VIEW obp_plain IS 'it''s ours';
            CREATE INDEX ix_obp_extra ON obp_stored (name)
            """
        );
        result = await With(CreateObjectTable(100, "old")).MigrateAsync(db);
        Assert.True(result.IsComplete, string.Join("; ", result.Tables[0].Reconciliation!.Blocked));
        Assert.All(result.Objects, o => Assert.Equal(DmObjectMigrationOutcome.Recreated, o.Outcome));
        Assert.Equal(100, (await db.GetColumnAsync(null, "obp_items", "name"))!.Length);
        Assert.True(await db.ExecuteScalarAsync<bool>("SELECT has_table_privilege('pg_monitor', 'obp_plain', 'SELECT')"));
        Assert.True(await db.ExecuteScalarAsync<bool>("SELECT has_table_privilege('pg_monitor', 'obp_stored', 'SELECT')"));
        Assert.Equal("it's ours", await db.ExecuteScalarAsync<string>("SELECT obj_description('obp_plain'::regclass)"));
        Assert.Contains("security_barrier=true", await db.ExecuteScalarAsync<string>("SELECT array_to_string(reloptions, ',') FROM pg_class WHERE relname = 'obp_plain'"));
        Assert.Equal(["ix_obp_extra", "ix_obp_stored_id"], (await db.PostgreSql().GetMaterializedViewAsync(null, "obp_stored"))!.Indexes.Select(i => i.IndexName).Order());

        // A view that is not registered stops the change, and then no view is dropped
        await db.ExecuteAsync("CREATE VIEW obp_foreign AS SELECT name FROM obp_items");
        result = await With(CreateObjectTable(200, "old")).MigrateAsync(db);
        Assert.False(result.IsComplete);
        Assert.Contains("used by a view", Assert.Single(result.Tables[0].Reconciliation!.Blocked).Note);
        Assert.All(result.Objects, o => Assert.Equal(DmObjectMigrationOutcome.Unchanged, o.Outcome));
        await db.ExecuteAsync("DROP VIEW obp_foreign");

        // A view changes although another registered one uses it
        result = await CreateObjectMigrator()
            .AddView(new DmView(null, "obp_top", "SELECT name FROM obp_stored"))
            .AddMaterializedView(new DmPostgreSqlMaterializedView(null, "obp_stored", "SELECT name FROM obp_items"))
            .MigrateAsync(db);
        Assert.True(result.IsComplete, string.Join("; ", result.Objects));
        Assert.Equal([DmObjectMigrationOutcome.Recreated, DmObjectMigrationOutcome.Updated], result.Objects.Select(o => o.Outcome));

        // An index goes with its column, and the others stay
        Assert.Equal("ix_obp_extra", Assert.Single((await db.PostgreSql().GetMaterializedViewAsync(null, "obp_stored"))!.Indexes).IndexName);
        result = await CreateObjectMigrator()
            .DropMaterializedView("obp_none")
            .AddView(new DmView(null, "obp_top", "SELECT name FROM obp_stored"))
            .AddMaterializedView(new DmPostgreSqlMaterializedView(null, "obp_stored", "SELECT name, id FROM obp_items"))
            .MigrateAsync(db);
        Assert.True(result.IsComplete, string.Join("; ", result.Objects));
        Assert.Equal([DmObjectMigrationOutcome.Recreated, DmObjectMigrationOutcome.Updated], result.Objects.Select(o => o.Outcome));

        // A view that cannot be created again undoes the whole run
        await Assert.ThrowsAsync<InvalidOperationException>(
            () =>
                CreateObjectMigrator()
                    .DropTable("obp_items")
                    .AddView(new DmView(null, "obp_top", "SELECT name FROM obp_stored"))
                    .AddMaterializedView(new DmPostgreSqlMaterializedView(null, "obp_stored", "SELECT name, id FROM obp_items"))
                    .AddView(new DmView(null, "obp_plain", "SELECT id, name FROM obp_items"))
                    .MigrateAsync(db)
        );
        Assert.True(await db.DoesTableExistAsync(null, "obp_items"));
        Assert.True(await db.DoesViewExistAsync(null, "obp_plain"));
        await ResetObjectTablesAsync(db);
    }

    [Fact]
    protected virtual async Task Functions_can_use_the_tables_of_the_same_run_Async()
    {
        using var db = await OpenConnectionAsync();
        await ResetObjectTablesAsync(db);
        var rows = new DmPostgreSqlFunction(null, "obp_rows", "SETOF obp_items", "SELECT * FROM obp_items");
        var ofInt = new DmPostgreSqlFunction(null, "obp_name", "text", "SELECT 'int'", "n int");
        var ofText = new DmPostgreSqlFunction(null, "obp_name", "text", "SELECT 'text'", "t text");
        var result = await CreateObjectMigrator()
            .AddFunction(rows)
            .AddFunction(ofInt)
            .AddFunction(ofText)
            .AddTable(CreateObjectTable(50))
            .MigrateAsync(db);
        Assert.True(result.IsComplete, string.Join("; ", result.Objects));
        Assert.Equal(2, result.Objects.Count);
        Assert.Equal("text", await db.ExecuteScalarAsync<string>("SELECT obp_name('a'::text)"));
        Assert.Throws<ArgumentException>(() => CreateObjectMigrator().AddFunction(ofInt).AddFunction(ofInt));

        // A column that the function returns changes too, because a function does not hold it
        result = await CreateObjectMigrator()
            .AddFunction(rows)
            .DropFunction("obp_name(int)")
            .DropFunction("obp_name(text)")
            .AddTable(CreateObjectTable(100))
            .MigrateAsync(db);
        Assert.True(result.IsComplete, string.Join("; ", result.Tables[0].Reconciliation!.Blocked));
        Assert.Equal([true, true], result.ObjectDrops.Select(d => d.Dropped));

        // The key of a function with many parameters is longer than the ledger has room for
        var many = $"obp_many({string.Join(", ", Enumerable.Repeat("character varying", 40))})";
        Assert.Single((await CreateObjectMigrator().DropFunction(many).MigrateAsync(db)).ObjectDrops);
        Assert.Empty((await CreateObjectMigrator().DropFunction(many).GetPlanAsync(db)).ObjectsToDrop);
        Assert.Equal(["obp_rows"], await db.PostgreSql().GetFunctionNamesAsync(null, "obp_*"));
        await ResetObjectTablesAsync(db);
    }

    [Fact]
    protected virtual async Task Only_the_views_of_a_changing_column_step_aside_and_they_lose_nothing_Async()
    {
        using var db = await OpenConnectionAsync();
        await ResetObjectTablesAsync(db);
        DmMigrator With(int length) =>
            CreateObjectMigrator()
                .AddTable(CreateObjectTable(length))
                .AddView(new DmView(null, "obp_names", "SELECT id, name FROM obp_items"))
                .AddView(new DmView(null, "obp_ids", "SELECT id FROM obp_items"));
        await With(50).MigrateAsync(db);
        await db.ExecuteAsync(
            """
            DROP ROLE IF EXISTS obp_owner; CREATE ROLE obp_owner; GRANT ALL ON SCHEMA public TO obp_owner; GRANT ALL ON obp_items TO obp_owner;
            CREATE VIEW obp_unknown AS SELECT old FROM obp_items;
            COMMENT ON VIEW obp_names IS 'the names'; COMMENT ON COLUMN obp_names.name IS 'one name';
            GRANT SELECT (name) ON obp_names TO pg_monitor; ALTER VIEW obp_names ALTER COLUMN name SET DEFAULT 'nobody';
            CREATE FUNCTION obp_rows() RETURNS trigger LANGUAGE plpgsql AS 'BEGIN INSERT INTO obp_items (id, name) VALUES (NEW.id, NEW.name); RETURN NEW; END';
            CREATE TRIGGER obp_insert INSTEAD OF INSERT ON obp_names FOR EACH ROW EXECUTE FUNCTION obp_rows();
            CREATE RULE obp_delete AS ON DELETE TO obp_names DO INSTEAD NOTHING;
            ALTER VIEW obp_names OWNER TO obp_owner
            """
        );
        async Task AssertSameAsync()
        {
            Assert.Equal("obp_owner", await db.ExecuteScalarAsync<string>("SELECT viewowner::text FROM pg_views WHERE viewname = 'obp_names'"));
            Assert.Equal("the names", await db.ExecuteScalarAsync<string>("SELECT obj_description('obp_names'::regclass)"));
            Assert.Equal("one name", await db.ExecuteScalarAsync<string>("SELECT col_description('obp_names'::regclass, attnum) FROM pg_attribute WHERE attrelid = 'obp_names'::regclass AND attname = 'name'"));
            Assert.True(await db.ExecuteScalarAsync<bool>("SELECT has_column_privilege('pg_monitor', 'obp_names', 'name', 'SELECT')"));
            await db.ExecuteAsync("DELETE FROM obp_items; INSERT INTO obp_names (id) VALUES (1); DELETE FROM obp_names");
            Assert.Equal("nobody", await db.ExecuteScalarAsync<string>("SELECT name FROM obp_items"));
        }

        // Not even a view that is not registered matters, because it uses another column
        await AssertSameAsync();
        var result = await With(100).MigrateAsync(db);
        Assert.True(result.IsComplete, string.Join("; ", result.Tables[0].Reconciliation!.Blocked));
        Assert.Equal([DmObjectMigrationOutcome.Recreated, DmObjectMigrationOutcome.Unchanged], result.Objects.Select(o => o.Outcome));
        await AssertSameAsync();

        // PostgreSQL does not replace a view that gets other columns, so this drops it
        Assert.True(await db.UpdateViewIfExistsAsync(null, "obp_names", "SELECT name, id FROM obp_items"));
        await AssertSameAsync();
        await ResetObjectTablesAsync(db);
        await db.ExecuteAsync("REVOKE ALL ON SCHEMA public FROM obp_owner; DROP ROLE obp_owner");
    }

    [Fact]
    protected virtual async Task A_refused_view_leaves_the_views_that_use_it_alone_Async()
    {
        using var db = await OpenConnectionAsync();
        await ResetObjectTablesAsync(db);
        DmMigrator With(string first, string second) =>
            CreateObjectMigrator()
                .AddTable(CreateObjectTable(50))
                .AddView(new DmView(null, "obp_first", first))
                .AddView(new DmView(null, "obp_second", second));
        await With("SELECT id FROM obp_items", "SELECT id FROM obp_first").MigrateAsync(db);
        var id = await db.ExecuteScalarAsync<long>("SELECT 'obp_second'::regclass::oid::bigint");

        var result = await With("SELECT nothing FROM obp_items", "SELECT nothing FROM obp_first").MigrateAsync(db);
        Assert.Equal([DmObjectMigrationOutcome.Pending, DmObjectMigrationOutcome.Pending], result.Objects.Select(o => o.Outcome));
        Assert.Equal(id, await db.ExecuteScalarAsync<long>("SELECT 'obp_second'::regclass::oid::bigint"));

        // A view that is declared as dropped does not stop anything either
        result = await CreateObjectMigrator()
            .AddTable(CreateObjectTable(50, "old"))
            .AddView(new DmView(null, "obp_first", "SELECT name FROM obp_items"))
            .DropView("obp_second")
            .MigrateAsync(db);
        Assert.True(result.IsComplete, string.Join("; ", result.Objects));
        Assert.True(Assert.Single(result.ObjectDrops).Dropped);
        await ResetObjectTablesAsync(db);
    }

    [Fact]
    protected virtual async Task A_materialized_view_is_only_created_again_when_it_differs_Async()
    {
        using var db = await OpenConnectionAsync();
        await ResetObjectTablesAsync(db);
        await db.CreateTableIfNotExistsAsync(CreateObjectTable(50));
        await db.ExecuteAsync("CREATE MATERIALIZED VIEW obp_stored WITH (fillfactor = 70) AS SELECT id, name FROM obp_items; CREATE MATERIALIZED VIEW obpxstored AS SELECT 1 AS one");
        async Task<bool> IsKeptAsync(string definition, params DmIndex[] indexes)
        {
            var before = await db.ExecuteScalarAsync<long>("SELECT 'obp_stored'::regclass::oid::bigint");
            Assert.True(await db.PostgreSql().UpdateMaterializedViewIfExistsAsync(new DmPostgreSqlMaterializedView(null, "obp_stored", definition, indexes, options: ["fillfactor=70"])));
            return before == await db.ExecuteScalarAsync<long>("SELECT 'obp_stored'::regclass::oid::bigint");
        }

        Assert.True(await IsKeptAsync("select id, name from {schema}.obp_items"));
        Assert.True(await IsKeptAsync("select id, name from obp_items", new DmIndex("ix_obp_a", [new("id")])));
        Assert.True(await IsKeptAsync("select id, name from obp_items", new DmIndex("ix_obp_a", [new("name")], isUnique: true)));
        var index = Assert.Single((await db.PostgreSql().GetMaterializedViewAsync(null, "obp_stored"))!.Indexes);
        Assert.Equal(("name", true), (index.Columns[0].ColumnName, index.IsUnique));
        Assert.False(await IsKeptAsync("select id, upper(name) as name from obp_items"));
        Assert.Single((await db.PostgreSql().GetMaterializedViewAsync(null, "obp_stored"))!.Indexes);
        await db.ExecuteAsync("DROP MATERIALIZED VIEW obpxstored");
        await ResetObjectTablesAsync(db);
    }

    [Fact]
    protected virtual async Task Drops_of_functions_are_checked_against_the_registered_ones_Async()
    {
        using var db = await OpenConnectionAsync();
        await ResetObjectTablesAsync(db);
        var ofInt = new DmPostgreSqlFunction(null, "obp_name", "text", "SELECT 'int'", "n int");
        var ofText = new DmPostgreSqlFunction(null, "obp_name", "text", "SELECT 'text'", "t text");
        await CreateObjectMigrator().AddFunction(ofInt).AddFunction(ofText).MigrateAsync(db);
        await Assert.ThrowsAsync<InvalidOperationException>(
            () => CreateObjectMigrator().AddFunction(ofInt).DropFunction("obp_name(integer)").MigrateAsync(db)
        );
        Assert.True((await CreateObjectMigrator().AddFunction(ofInt).DropFunction("obp_name(text)").MigrateAsync(db)).ObjectDrops[0].Dropped);

        // One name for two functions is not enough to drop one
        await db.PostgreSql().CreateFunctionIfNotExistsAsync(ofText);
        var result = await CreateObjectMigrator().DropFunction("obp_name").MigrateAsync(db);
        Assert.Contains("Add the types", Assert.Single(result.ObjectDrops).Blocked);
        await ResetObjectTablesAsync(db);
    }

    [Fact]
    protected virtual async Task A_materialized_view_that_steps_aside_keeps_its_rows_Async()
    {
        using var db = await OpenConnectionAsync();
        await ResetObjectTablesAsync(db);
        DmMigrator With(int length) =>
            CreateObjectMigrator()
                .AddTable(CreateObjectTable(length))
                .AddMaterializedView(new DmPostgreSqlMaterializedView(null, "obp_stored", "SELECT id, name FROM obp_items", isPopulated: false));
        await With(50).MigrateAsync(db);
        await db.ExecuteAsync("INSERT INTO obp_items (id, name) VALUES (1, 'a'); REFRESH MATERIALIZED VIEW obp_stored");
        var result = await With(100).MigrateAsync(db);
        Assert.Equal(DmObjectMigrationOutcome.Recreated, result.Objects.Single().Outcome);
        Assert.Equal("a", await db.ExecuteScalarAsync<string>("SELECT name FROM obp_stored"));
        await ResetObjectTablesAsync(db);
    }

    [Fact]
    protected virtual async Task Drops_are_tried_in_every_order_and_never_contradict_a_new_function_Async()
    {
        using var db = await OpenConnectionAsync();
        await ResetObjectTablesAsync(db);
        await db.ExecuteAsync("CREATE VIEW obp_v1 AS SELECT 1 AS a; CREATE VIEW obp_v2 AS SELECT a FROM obp_v1; CREATE VIEW obp_v3 AS SELECT a FROM obp_v2");
        var result = await CreateObjectMigrator().DropView("obp_v1").DropView("obp_v2").DropView("obp_v3").MigrateAsync(db);
        Assert.Equal([true, true, true], result.ObjectDrops.Select(d => d.Dropped));

        // The function does not exist yet, and "int" and "integer" are one type
        var ofInt = new DmPostgreSqlFunction(null, "obp_name", "text", "SELECT 'int'", "n int");
        foreach (var schema in new[] { null, "public" })
        {
            await Assert.ThrowsAsync<InvalidOperationException>(
                () => CreateObjectMigrator().AddFunction(ofInt).DropFunction(schema, "obp_name(integer)").MigrateAsync(db)
            );
            Assert.False(await db.PostgreSql().DoesFunctionExistAsync(null, "obp_name"));
        }

        await ResetObjectTablesAsync(db);
    }
}

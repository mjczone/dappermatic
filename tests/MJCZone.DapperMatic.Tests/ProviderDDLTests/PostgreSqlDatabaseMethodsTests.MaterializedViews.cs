using Dapper;
using MJCZone.DapperMatic.DataAnnotations;
using MJCZone.DapperMatic.Models;

namespace MJCZone.DapperMatic.Tests.ProviderDDLTests;

public abstract partial class PostgreSqlDatabaseMethodsTests<TDatabaseFixture>
{
    [Fact]
    protected virtual async Task Materialized_views_have_all_the_methods_Async()
    {
        using var db = await OpenConnectionAsync();
        await InitFreshSchemaAsync(db, "my_app");
        var methods = db.PostgreSql();
        await methods.DropMaterializedViewIfExistsAsync<OrderTotal>();
        await db.ExecuteAsync("CREATE TABLE my_app.mv_orders (user_id int, amount numeric); INSERT INTO my_app.mv_orders VALUES (1, 5), (1, 6)");
        Assert.False(await methods.UpdateMaterializedViewIfExistsAsync<OrderTotal>());
        Assert.False(await methods.RefreshMaterializedViewIfExistsAsync<OrderTotal>());
        Assert.True(await methods.CreateMaterializedViewIfNotExistsAsync<OrderTotal>());
        Assert.False(await methods.CreateMaterializedViewIfNotExistsAsync(typeof(OrderTotal)));
        Assert.True(await methods.DoesMaterializedViewExistAsync<OrderTotal>());
        Assert.Equal(["mv_order_totals"], await methods.GetMaterializedViewNamesAsync("my_app"));
        Assert.Empty(await db.GetViewNamesAsync("my_app"));

        // A refresh stores the new result, and others can read the view meanwhile
        await db.ExecuteAsync("INSERT INTO my_app.mv_orders VALUES (2, 1)");
        Assert.Equal(1, await db.ExecuteScalarAsync<int>("SELECT count(*) FROM my_app.mv_order_totals"));
        Assert.True(await methods.RefreshMaterializedViewIfExistsAsync<OrderTotal>(isConcurrent: true));
        Assert.Equal(2, await db.ExecuteScalarAsync<int>("SELECT count(*) FROM my_app.mv_order_totals"));

        var read = await methods.GetMaterializedViewAsync<OrderTotal>();
        Assert.Equal((true, 2, "fillfactor=70"), (read!.IsPopulated, read.Indexes.Count, read.Options.Single()));
        Assert.Contains(read.Indexes, i => i.IsUnique && i.Columns.Single().ColumnName == "user_id");
        Assert.Contains(read.Indexes, i => i is DmPostgreSqlIndex { Method: "brin" });

        // What was read creates the same view again
        Assert.True(await methods.DropMaterializedViewIfExistsAsync<OrderTotal>());
        Assert.True(await methods.CreateMaterializedViewIfNotExistsAsync(read));
        var again = await methods.GetMaterializedViewAsync<OrderTotal>();
        Assert.Equal(read.Definition, again!.Definition);
        Assert.Equal(read.Indexes.Select(i => $"{i.IndexName} {i}"), again.Indexes.Select(i => $"{i.IndexName} {i}"));

        // An update keeps the permissions and the indexes, and an index can be added by itself
        await db.ExecuteAsync("GRANT SELECT ON my_app.mv_order_totals TO PUBLIC");
        Assert.True(await db.CreateIndexIfNotExistsAsync("my_app", "mv_order_totals", "ix_extra", [new("user_id"), new("total")]));
        Assert.True(await methods.UpdateMaterializedViewIfExistsAsync("my_app", "mv_order_totals", "SELECT user_id, max(amount) AS total FROM {schema}.mv_orders GROUP BY user_id"));
        Assert.Equal(6, await db.ExecuteScalarAsync<int>("SELECT total FROM my_app.mv_order_totals WHERE user_id = 1"));
        Assert.True(await methods.UpdateMaterializedViewIfExistsAsync<OrderTotal>());
        Assert.Equal(3, (await methods.GetMaterializedViewAsync<OrderTotal>())!.Indexes.Count);
        Assert.True(await db.ExecuteScalarAsync<bool>("SELECT has_table_privilege('pg_monitor', 'my_app.mv_order_totals', 'SELECT')"));

        // A refused update keeps the old one
        await Assert.ThrowsAsync<Npgsql.PostgresException>(
            () => methods.UpdateMaterializedViewIfExistsAsync("my_app", "mv_order_totals", "SELECT 1 AS other")
        );
        Assert.Equal(11, await db.ExecuteScalarAsync<int>("SELECT total FROM my_app.mv_order_totals WHERE user_id = 1"));

        Assert.True(await methods.RenameMaterializedViewIfExistsAsync<OrderTotal>("mv_renamed"));
        Assert.False(await methods.RenameMaterializedViewIfExistsAsync<OrderTotal>("mv_renamed"));
        await Assert.ThrowsAnyAsync<ArgumentException>(() =>
            methods.RenameMaterializedViewIfExistsAsync("my_app", "mv_renamed", " ")
        );
        Assert.True(await methods.DropMaterializedViewIfExistsAsync("my_app", "mv_renamed"));

        Assert.True(await methods.CreateMaterializedViewIfNotExistsAsync("my_app", "mv_empty", "SELECT 1 AS id", isPopulated: false));
        Assert.False((await methods.GetMaterializedViewAsync("my_app", "mv_empty"))!.IsPopulated);
        await Assert.ThrowsAsync<ArgumentException>(
            () => methods.CreateMaterializedViewIfNotExistsAsync("my_app", "mv_bad", "SELECT 1 AS id", options: ["a) AS SELECT 1 --"])
        );
    }

    [DmPostgreSqlMaterializedView("SELECT user_id, sum(amount) AS total FROM {schema}.mv_orders GROUP BY user_id", "my_app", "mv_order_totals", options: ["fillfactor=70"])]
    [DmIndex(isUnique: true, columnNames: ["user_id"])]
    [DmPostgreSqlIndex(columnNames: ["total"], Method = "brin")]
    public class OrderTotal
    {
        public int UserId { get; set; }

        public decimal Total { get; set; }
    }

    [Fact]
    protected virtual async Task A_materialized_view_keeps_its_rows_and_settings_Async()
    {
        using var db = await OpenConnectionAsync();
        await InitFreshSchemaAsync(db, "my_app");
        var methods = db.PostgreSql();
        DmPostgreSqlMaterializedView View(string definition) =>
            new("my_app", "mv_kept", definition, [new DmIndex("ix_kept", [new("a")])], isPopulated: false, options: ["autovacuum_enabled"]);
        Assert.True(await methods.CreateMaterializedViewIfNotExistsAsync(View("SELECT 1 AS a, 2 AS b, 'x'::text AS t")));
        await db.ExecuteAsync(
            """
            REFRESH MATERIALIZED VIEW my_app.mv_kept;
            CREATE STATISTICS my_app.st_kept (dependencies) ON a, b FROM my_app.mv_kept; COMMENT ON STATISTICS my_app.st_kept IS 'it''s both';
            ALTER STATISTICS my_app.st_kept SET STATISTICS 50;
            ALTER MATERIALIZED VIEW my_app.mv_kept ALTER COLUMN a SET STATISTICS 200; ALTER MATERIALIZED VIEW my_app.mv_kept ALTER COLUMN a SET (n_distinct = 7);
            ALTER MATERIALIZED VIEW my_app.mv_kept ALTER COLUMN t SET STORAGE EXTERNAL; ALTER MATERIALIZED VIEW my_app.mv_kept ALTER COLUMN t SET COMPRESSION pglz;
            COMMENT ON INDEX my_app.ix_kept IS 'the index'
            """
        );

        // An option without a value is on, so this is still the same view
        var id = await db.ExecuteScalarAsync<long>("SELECT 'my_app.mv_kept'::regclass::oid::bigint");
        Assert.True(await methods.UpdateMaterializedViewIfExistsAsync(View("SELECT 1 AS a, 2 AS b, 'x'::text AS t")));
        Assert.Equal(id, await db.ExecuteScalarAsync<long>("SELECT 'my_app.mv_kept'::regclass::oid::bigint"));

        Assert.True(await methods.UpdateMaterializedViewIfExistsAsync(View("SELECT 5 AS a, 2 AS b, 'x'::text AS t")));
        Assert.Equal(5, await db.ExecuteScalarAsync<int>("SELECT a FROM my_app.mv_kept"));
        Assert.Equal(
            ["200 n_distinct=7", "e p", "it's both", "the index"],
            await db.QueryAsync<string>(
                """
                SELECT concat_ws(' ', attstattarget, (SELECT o FROM unnest(attoptions) o WHERE o LIKE 'n\_%')) AS x FROM pg_attribute WHERE attrelid = 'my_app.mv_kept'::regclass AND attname = 'a'
                UNION ALL
                SELECT concat_ws(' ', attstorage, attcompression) FROM pg_attribute WHERE attrelid = 'my_app.mv_kept'::regclass AND attname = 't'
                UNION ALL
                SELECT obj_description(oid, 'pg_statistic_ext') FROM pg_statistic_ext WHERE stxname = 'st_kept' AND stxstattarget = 50
                UNION ALL
                SELECT obj_description('my_app.ix_kept'::regclass, 'pg_class')
                ORDER BY 1
                """
            )
        );

        // Without the column, what belongs to it goes, and the rest stays
        // and so do settings that the new type of a column cannot have
        Assert.True(await methods.UpdateMaterializedViewIfExistsAsync(View("SELECT 6 AS a, 1 AS t")));
        Assert.Equal(0, await db.ExecuteScalarAsync<int>("SELECT count(*) FROM pg_statistic_ext WHERE stxname = 'st_kept'"));
        Assert.Equal(6, await db.ExecuteScalarAsync<int>("SELECT a FROM my_app.mv_kept"));
        await methods.DropMaterializedViewIfExistsAsync("my_app", "mv_kept");
    }

    [Fact]
    protected virtual async Task A_view_keeps_the_comments_on_its_triggers_and_rules_Async()
    {
        using var db = await OpenConnectionAsync();
        await InitFreshSchemaAsync(db, "my_app");
        await db.ExecuteAsync(
            """
            CREATE VIEW my_app.cv AS SELECT 1 AS a;
            CREATE FUNCTION my_app.cv_insert() RETURNS trigger LANGUAGE plpgsql AS 'begin return new; end';
            CREATE TRIGGER cv_trigger INSTEAD OF INSERT ON my_app.cv FOR EACH ROW EXECUTE FUNCTION my_app.cv_insert();
            CREATE RULE cv_rule AS ON DELETE TO my_app.cv DO INSTEAD NOTHING;
            COMMENT ON TRIGGER cv_trigger ON my_app.cv IS 'the trigger'; COMMENT ON RULE cv_rule ON my_app.cv IS 'the rule'
            """
        );
        Assert.True(await db.UpdateViewIfExistsAsync("my_app", "cv", "SELECT 2 AS b, 1 AS a"));
        Assert.Equal("the trigger", await db.ExecuteScalarAsync<string>("SELECT obj_description(oid, 'pg_trigger') FROM pg_trigger WHERE tgname = 'cv_trigger'"));
        Assert.Equal("the rule", await db.ExecuteScalarAsync<string>("SELECT obj_description(oid, 'pg_rewrite') FROM pg_rewrite WHERE rulename = 'cv_rule'"));
    }
}

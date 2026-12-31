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
}

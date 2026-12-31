using Dapper;
using MJCZone.DapperMatic.Models;

namespace MJCZone.DapperMatic.Tests.ProviderDDLTests;

public abstract partial class SqlServerDatabaseMethodsTests<TDatabaseFixture>
{
    [Fact]
    protected virtual async Task Every_option_of_a_trigger_comes_back_from_the_database_Async()
    {
        const DmSqlServerTriggerTiming after = DmSqlServerTriggerTiming.After;
        const DmSqlServerTriggerEvents update = DmSqlServerTriggerEvents.Update;
        using var db = await OpenConnectionAsync();
        await ResetTriggerTablesAsync(db);
        await db.DropTableIfExistsAsync(null, "tg_all");
        const string log = "INSERT INTO tr_audit (order_id, note) SELECT id, ";
        DmSqlServerTrigger[] triggers =
        [
            new("t1_instead", DmSqlServerTriggerTiming.InsteadOf, DmSqlServerTriggerEvents.Insert, "INSERT INTO tg_all (id, name) SELECT id, UPPER(name) FROM inserted"),
            new("t2_many", after, update | DmSqlServerTriggerEvents.Delete, "-- as it is\nSET NOCOUNT ON;\n" + log + "N'it''s' FROM deleted"),
            new("t3_owner", after, update, log + "USER_NAME() FROM inserted", executeAs: "OWNER"),
            new("t4_user", after, update, log + "USER_NAME() FROM inserted", executeAs: "guest", isEnabled: false),
            new("t5_replication", after, update, log + "'r' FROM inserted", isNotForReplication: true),
            new("t6_disabled", after, update, log + "'never' FROM inserted", isEnabled: false),
        ];
        DmTable Table(params DmProviderElement[] elements) =>
            new(
                null,
                "tg_all",
                [
                    new DmColumn(null, "tg_all", "id", typeof(int), isPrimaryKey: true),
                    new DmColumn(null, "tg_all", "name", typeof(string), length: 50, isNullable: true),
                ]
            )
            {
                ProviderElements = [.. elements],
            };
        Assert.True(await db.CreateTableIfNotExistsAsync(Table(triggers)));
        await AssertCreatesTheSameAgainAsync(db, null, "tg_all");
        var plan = await db.GetTableReconciliationPlanAsync(Table(triggers), applySafeAlterations: true);
        Assert.False(plan.HasChanges, string.Join("; ", plan.ProviderElementChanges));
        Assert.Empty(plan.Drift);

        await db.ExecuteAsync("INSERT INTO tg_all (id, name) VALUES (1, 'a')");
        await db.ExecuteAsync("UPDATE tg_all SET name = name + 'b'");
        Assert.Equal("Ab", await db.ExecuteScalarAsync<string>("SELECT name FROM tg_all"));
        Assert.Equal(["dbo", "it's", "r"], (await GetNotesAsync(db)).Order(StringComparer.Ordinal));

        // On, off, and a trigger that is off stays off when it changes
        var on = new DmSqlServerTrigger("t6_disabled", after, update, log + "'on' FROM inserted");
        Assert.Single((await db.ReconcileTableAsync(Table([.. triggers[..5], on]), applySafeAlterations: true)).ProviderElementChanges);
        Assert.False((await db.GetTableReconciliationPlanAsync(Table([.. triggers[..5], on]), applySafeAlterations: true)).HasChanges);
        Assert.Single((await db.ReconcileTableAsync(Table(triggers), applySafeAlterations: true)).ProviderElementChanges);
        Assert.False((await db.SqlServer().GetTriggerAsync(null, "tg_all", "t6_disabled"))!.IsEnabled);

        // What a model cannot describe is not lost
        await db.ExecuteAsync("EXEC sp_settriggerorder 't5_replication', 'First', 'UPDATE'");
        await db.ExecuteAsync("CREATE TRIGGER t7_secret ON tg_all WITH ENCRYPTION AFTER UPDATE AS SELECT 1 AS x");
        var changed = new DmSqlServerTrigger("t5_replication", after, update, log + "'s' FROM inserted");
        plan = await db.GetTableReconciliationPlanAsync(Table([.. triggers[..4], changed, triggers[5]]), applySafeAlterations: true);
        Assert.Empty(plan.ProviderElementChanges);
        Assert.Equal(["t5_replication", "t7_secret"], plan.Drift.Select(d => d.Name).Order());
        await Assert.ThrowsAsync<InvalidOperationException>(() => db.SqlServer().RenameTriggerIfExistsAsync(null, "tg_all", "t7_secret", "t8"));
        await db.DropTableIfExistsAsync(null, "tg_all");
    }
}

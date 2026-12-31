using Dapper;
using MJCZone.DapperMatic.Models;
using Xunit.Abstractions;

namespace MJCZone.DapperMatic.Tests.ProviderDDLTests;

/// <summary>
/// The options of triggers on MySQL and MariaDB. Both run these tests.
/// </summary>
public abstract partial class MySqlTriggerDatabaseMethodsTests(ITestOutputHelper output) : MySqlIndexDatabaseMethodsTests(output)
{
    [Fact]
    public async Task Every_option_of_a_trigger_comes_back_from_the_database_Async()
    {
        using var db = await OpenConnectionAsync();
        const DmMySqlTriggerTiming before = DmMySqlTriggerTiming.Before;
        const DmMySqlTriggerEvents update = DmMySqlTriggerEvents.Update;
        DmMySqlTrigger[] triggers =
        [
            new("t3_first", before, update, "SET NEW.name = CONCAT(NEW.name, '1')"),
            new("t2_second", before, update, "-- it's\nSET NEW.name = CONCAT(NEW.name, '2'); -- for each row"),
            new("t1_third", before, update, "BEGIN DECLARE x varchar(9) DEFAULT 'a\\'b'; SET NEW.kind = x; SET NEW.name = CONCAT(NEW.name, '3'); END"),
        ];
        await CreateOptionsTableAsync(db, triggers);
        await db.ExecuteAsync("INSERT INTO tg_all (id, name) VALUES (1, 'n')");
        async Task<string?> UpdateAsync()
        {
            await db.ExecuteAsync("UPDATE tg_all SET name = 'n'");
            return await db.ExecuteScalarAsync<string>("SELECT CONCAT(name, kind) FROM tg_all");
        }

        Assert.Equal("n123a'b", await UpdateAsync());

        // A changed trigger keeps its place
        var changed = new DmMySqlTrigger("t2_second", before, update, "SET NEW.name = CONCAT(NEW.name, 'x')");
        Assert.True(await db.MySql().AlterTriggerIfExistsAsync(null, "tg_all", changed));
        Assert.Equal("n1x3a'b", await UpdateAsync());

        // More than one event, and columns
        var many = new DmMySqlTrigger("t4_many", DmMySqlTriggerTiming.After, update | DmMySqlTriggerEvents.Insert, "INSERT INTO tr_audit (order_id, note) VALUES (NEW.id, 'many')", updateOf: ["kind", "name"]);
        var version = await db.ExecuteScalarAsync<string>("SELECT VERSION()");
        if (version!.Contains("MariaDB", StringComparison.Ordinal) && await db.GetDatabaseVersionAsync() >= new Version(12, 0))
        {
            await CreateOptionsTableAsync(db, many);
            await db.ExecuteAsync("INSERT INTO tg_all (id, name) VALUES (1, 'n')");
            await db.ExecuteAsync("UPDATE tg_all SET id = 2");
            await db.ExecuteAsync("UPDATE tg_all SET kind = 'k'");
            Assert.Equal(["many", "many"], await GetNotesAsync(db));
        }
        else
        {
            await Assert.ThrowsAsync<NotSupportedException>(() => db.MySql().CreateTriggerIfNotExistsAsync(null, "tg_all", many));
            await Assert.ThrowsAsync<NotSupportedException>(() => db.GetTableReconciliationPlanAsync(OptionsTable(many)));
        }

        await db.DropTableIfExistsAsync(null, "tg_all");
    }

    [Fact]
    public async Task A_refused_trigger_leaves_the_others_as_they_were_Async()
    {
        using var db = await OpenConnectionAsync();
        const DmMySqlTriggerTiming before = DmMySqlTriggerTiming.Before;
        const DmMySqlTriggerEvents update = DmMySqlTriggerEvents.Update;
        DmMySqlTrigger Add(string name, string text, params string[] previous) =>
            new(name, before, update, $"SET NEW.name = CONCAT(NEW.name, '{text}')", previousNames: previous);
        await CreateOptionsTableAsync(db, Add("t3", "1"), Add("t2", "2"), Add("t1", "3"));
        await db.ExecuteAsync("INSERT INTO tg_all (id, name) VALUES (1, 'n')");
        async Task<string?> UpdateAsync()
        {
            await db.ExecuteAsync("UPDATE tg_all SET name = 'n'");
            return await db.ExecuteScalarAsync<string>("SELECT name FROM tg_all");
        }

        // MySQL cannot undo the rename of the first or the change of the second, so DapperMatic does
        var refused = new DmMySqlTrigger("t1", before, update, "SET NEW.nothing = 1");
        await Assert.ThrowsAnyAsync<System.Data.Common.DbException>(
            () => db.ReconcileTableAsync(OptionsTable(Add("t4", "1", "t3"), Add("t2", "x"), refused), applySafeAlterations: true)
        );
        Assert.Equal("n123", await UpdateAsync());
        Assert.Equal(["t1", "t2", "t3"], (await db.MySql().GetTriggerNamesAsync(null, "tg_all")).Order());

        // A trigger keeps its place before one that is renamed or dropped by the same change
        await db.ReconcileTableAsync(OptionsTable(Add("t0", "3", "t1"), Add("t2", "x"), Add("t3", "1")), applySafeAlterations: true);
        Assert.Equal("n1x3", await UpdateAsync());
        var dropping = OptionsTable(Add("t0", "3"), Add("t3", "y"));
        dropping.ProviderElements.Add(new DmDroppedTrigger(DbProviderType.MySql, "t2"));
        await db.ReconcileTableAsync(dropping, applySafeAlterations: true, applyDrops: true);
        Assert.Equal("ny3", await UpdateAsync());

        // A new table does not stay behind without its trigger
        await db.DropTableIfExistsAsync(null, "tg_all");
        await Assert.ThrowsAnyAsync<System.Data.Common.DbException>(() => db.CreateTableIfNotExistsAsync(OptionsTable(refused)));
        Assert.False(await db.DoesTableExistAsync(null, "tg_all"));

        // An empty block
        await db.CreateTableIfNotExistsAsync(OptionsTable());
        await db.ExecuteAsync("CREATE TRIGGER t1 BEFORE UPDATE ON tg_all FOR EACH ROW BEGIN\nEND");
        Assert.NotNull(await db.MySql().GetTriggerAsync(null, "tg_all", "t1"));

        // A model that drops a column which its own trigger uses is refused before anything changes
        var broken = OptionsTable(Add("t1", "1"));
        broken.Columns.RemoveAll(c => c.ColumnName == "name");
        broken.DroppedColumns = ["name"];
        await Assert.ThrowsAsync<InvalidOperationException>(() => db.ReconcileTableAsync(broken, applySafeAlterations: true, applyDrops: true));
        Assert.True(await db.DoesColumnExistAsync(null, "tg_all", "name"));
        await db.DropTableIfExistsAsync(null, "tg_all");
    }
}

using Dapper;
using MJCZone.DapperMatic.Models;
using Xunit.Abstractions;

namespace MJCZone.DapperMatic.Tests.ProviderDDLTests;

/// <summary>
/// The options of triggers on SQLite. Both drivers run these tests.
/// </summary>
public abstract class SqliteTriggerDatabaseMethodsTests(ITestOutputHelper output) : TableRebuildDatabaseMethodsTests(output)
{
    [Fact]
    public async Task Every_option_of_a_trigger_comes_back_from_the_database_Async()
    {
        using var db = await OpenConnectionAsync();
        const DmSqliteTriggerTiming after = DmSqliteTriggerTiming.After;
        const string log = "INSERT INTO tr_audit (order_id, note) VALUES";
        await CreateOptionsTableAsync(
            db,
            new DmSqliteTrigger("t1_of", after, DmSqliteTriggerEvent.Update, $"{log} (NEW.id, 'of') -- end", updateOf: ["kind", "name"]),
            new DmSqliteTrigger("t2_when", after, DmSqliteTriggerEvent.Update, $"{log} (NEW.id, CASE WHEN NEW.kind = 'end' THEN 'x' ELSE 'y' END); SELECT 1", when: "(NEW.id = 1) OR (NEW.id = 2)"),
            new DmSqliteTrigger("t3_before", DmSqliteTriggerTiming.Before, DmSqliteTriggerEvent.Delete, $"{log} (OLD.id, 'gone')")
        );
        await db.ExecuteAsync("INSERT INTO tg_all (id, name) VALUES (1, 'n')");
        await db.ExecuteAsync("UPDATE tg_all SET kind = 'end'");
        await db.ExecuteAsync("UPDATE tg_all SET id = 3");
        await db.ExecuteAsync("DELETE FROM tg_all");
        Assert.Equal(["gone", "of", "x"], (await GetNotesAsync(db)).Order(StringComparer.Ordinal));

        // One that was written by hand
        await db.ExecuteAsync("create trigger if not exists [by hand] update of [kind] on tg_all when new.id=1 begin select 1; end");
        var read = (await db.Sqlite().GetTriggerAsync(null, "tg_all", "by hand"))!;
        Assert.Equal(DmSqliteTriggerTiming.Before, read.Timing);
        Assert.Equal(["kind"], read.UpdateOf);
        Assert.Equal("new.id=1", read.When);
        Assert.Equal("select 1;", read.Body);
        await db.DropTableIfExistsAsync(null, "tg_all");
    }
}

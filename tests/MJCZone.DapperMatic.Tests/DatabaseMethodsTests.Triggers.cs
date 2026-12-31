using System.Data;
using Dapper;
using MJCZone.DapperMatic.DataAnnotations;
using MJCZone.DapperMatic.Migrations;
using MJCZone.DapperMatic.Models;
using MJCZone.DapperMatic.Providers.Base;

namespace MJCZone.DapperMatic.Tests;

public abstract partial class DatabaseMethodsTests
{
    /// <summary>
    /// Every database has the same methods for triggers, and each takes its own kind.
    /// </summary>
    [Fact]
    protected virtual async Task Triggers_can_be_created_read_changed_renamed_and_dropped_Async()
    {
        using var db = await OpenConnectionAsync();
        await ResetTriggerTablesAsync(db);
        await db.CreateTableIfNotExistsAsync<TrOrder1>();
        await (
            db.GetDbProviderType() switch
            {
                DbProviderType.PostgreSql => CheckTriggerMethodsAsync(db, db.PostgreSql()),
                DbProviderType.SqlServer => CheckTriggerMethodsAsync(db, db.SqlServer()),
                DbProviderType.MySql => CheckTriggerMethodsAsync(db, db.MySql()),
                _ => CheckTriggerMethodsAsync(db, db.Sqlite()),
            }
        );
    }

    private static async Task CheckTriggerMethodsAsync<T>(IDbConnection db, DatabaseConnectionMethods<T> methods)
        where T : DmProviderTrigger
    {
        T Declared(Type model) => DmTableFactory.GetTable(model).ProviderElements.OfType<T>().Single();
        var (first, changed) = (Declared(typeof(TrOrder1)), Declared(typeof(TrOrder1Changed)));

        // CREATE TABLE created it
        Assert.Equal(["tr_status"], await methods.GetTriggerNamesAsync<TrOrder1>());
        Assert.False(await methods.CreateTriggerIfNotExistsAsync<TrOrder1>(first));
        await db.ExecuteAsync("INSERT INTO tr_orders (id, status, total) VALUES (1, 'new', 1), (2, 'new', 2)");
        await db.ExecuteAsync("UPDATE tr_orders SET status = 'paid'");
        await db.ExecuteAsync("UPDATE tr_orders SET total = 3");
        Assert.Equal(["it's paid", "it's paid"], await GetNotesAsync(db));

        // What was read creates the same thing again
        var read = (await methods.GetTriggerAsync(typeof(TrOrder1), "TR_STATUS"))!;
        Assert.True(await methods.DropTriggerIfExistsAsync(null, "tr_orders", "tr_status"));
        Assert.False(await methods.DropTriggerIfExistsAsync<TrOrder1>("tr_status"));
        Assert.False(await methods.DoesTriggerExistAsync<TrOrder1>("tr_status"));
        Assert.Null(await methods.GetTriggerAsync<TrOrder1>("tr_status"));
        Assert.True(await methods.CreateTriggerIfNotExistsAsync(null, "tr_orders", read));
        Assert.Equal(read.ToString(), (await methods.GetTriggerAsync<TrOrder1>("tr_status"))!.ToString());
        Assert.Equal(read.Body, (await methods.GetTriggerAsync<TrOrder1>("tr_status"))!.Body);

        Assert.True(await methods.AlterTriggerIfExistsAsync<TrOrder1>(changed));
        Assert.True(await methods.RenameTriggerIfExistsAsync<TrOrder1>("tr_status", "tr_renamed"));
        Assert.False(await methods.RenameTriggerIfExistsAsync<TrOrder1>("tr_status", "tr_renamed"));
        Assert.False(await methods.AlterTriggerIfExistsAsync<TrOrder1>(changed));
        await db.ExecuteAsync("UPDATE tr_orders SET status = 'sent' WHERE id = 1");
        Assert.Equal(["it's paid", "it's paid", "now sent"], await GetNotesAsync(db));

        Assert.Single(await methods.GetTriggersAsync<TrOrder1>("tr_ren*"));
        Assert.Empty(await methods.GetTriggersAsync(null, "tr_orders", "x*"));
        Assert.Equal(["tr_renamed"], await methods.GetTriggerNamesAsync(null, "tr_orders"));

        // A body that the database refuses leaves the trigger that was there
        if (await Record.ExceptionAsync(() => methods.AlterTriggerIfExistsAsync<TrOrder1>(Renamed(Declared(typeof(TrBroken))))) is { } refused)
        {
            Assert.IsType<System.Data.Common.DbException>(refused, exactMatch: false);
            Assert.True(await methods.DoesTriggerExistAsync<TrOrder1>("tr_renamed"));
            await db.ExecuteAsync("UPDATE tr_orders SET status = 'back' WHERE id = 1");
            Assert.Contains("now back", await GetNotesAsync(db));
        }

        // Nothing stays behind when the table goes
        await db.DropTableIfExistsAsync(null, "tr_orders");
        await db.CreateTableIfNotExistsAsync<TrOrder1>();
        Assert.Equal(["tr_status"], await methods.GetTriggerNamesAsync<TrOrder1>());

        static T Renamed(T trigger) => (T)trigger.WithName("tr_renamed");
    }

    [Fact]
    protected virtual async Task A_table_with_triggers_is_created_the_same_from_what_was_read_Async()
    {
        using var db = await OpenConnectionAsync();
        await ResetTriggerTablesAsync(db);
        await db.CreateTableIfNotExistsAsync<TrOrder1>();
        var read = await AssertCreatesTheSameAgainAsync(db, null, "tr_orders");
        Assert.Single(read.ProviderElements.OfType<DmProviderTrigger>());
    }

    [Fact]
    protected virtual async Task Migrator_manages_the_triggers_of_a_model_Async()
    {
        using var db = await OpenConnectionAsync();
        await ResetTriggerTablesAsync(db);
        async Task<DmTableReconciliationResult?> MigrateAsync<T>(DmMigrationOptions? options = null)
        {
            options ??= new DmMigrationOptions();
            options.TableStateTableName = "tr_ledger";
            var result = Assert.Single((await new DmMigrator(options).AddTable<T>().MigrateAsync(db)).Tables);
            return result.Reconciliation;
        }

        async Task<string> UpdateAsync(string column, string value)
        {
            await db.ExecuteAsync($"UPDATE tr_orders SET {column} = @value", new { value });
            return (await GetNotesAsync(db)).Last();
        }

        await MigrateAsync<TrOrder1>();
        Assert.Null(await MigrateAsync<TrOrder1>());
        await db.ExecuteAsync("INSERT INTO tr_orders (id, status, total) VALUES (1, 'new', 1)");
        Assert.Equal("it's a", await UpdateAsync("status", "a"));
        await AssertNothingToDoAsync<TrOrder1>(db);

        // Another body
        var changed = (await MigrateAsync<TrOrder1Changed>())!;
        Assert.Equal(DmProviderElementChangeType.Changed, Assert.Single(changed.ProviderElementChanges).ChangeType);
        Assert.Equal("now b", await UpdateAsync("status", "b"));
        await AssertNothingToDoAsync<TrOrder1Changed>(db);

        // The column that the trigger uses gets another name, and the trigger too
        var renamed = (await MigrateAsync<TrOrder2>())!;
        Assert.Empty(renamed.Blocked);
        Assert.Equal("state c", await UpdateAsync("state", "c"));
        await AssertNothingToDoAsync<TrOrder2>(db);

        // A trigger that is not in the model stays, and a change that would break it is blocked. SQLite renames the column in it.
        var undeclared = (await MigrateAsync<TrOrder3>())!;
        Assert.Contains(undeclared.Drift, d => d.Name == "tr_state");
        if (db.GetDbProviderType() == DbProviderType.Sqlite)
        {
            Assert.Empty(undeclared.Blocked);
            Assert.Equal("state d", await UpdateAsync("status", "d"));
        }
        else
        {
            Assert.Contains(undeclared.Blocked, b => b.ToString().Contains("tr_state", StringComparison.Ordinal));
            Assert.Equal("state d", await UpdateAsync("state", "d"));
        }

        var broken = (await MigrateAsync<TrOrder5>())!;
        Assert.Contains(broken.Blocked, b => b.ToString().Contains("tr_state", StringComparison.Ordinal));

        // Declared as dropped, it goes, and then nothing is in the way
        var dropped = (await MigrateAsync<TrOrder4>())!;
        Assert.Contains(dropped.ProviderElementChanges, c => c.ChangeType == DmProviderElementChangeType.Dropped);
        Assert.Empty(dropped.Blocked);
        Assert.Equal("state d", await UpdateAsync("status", "e"));
        await AssertNothingToDoAsync<TrOrder4>(db);
    }

    [DmTable(null, "tr_orders")]
    [DmDroppedColumns("state", "status")]
    public class TrOrder5
    {
        [DmColumn("id", isPrimaryKey: true)]
        public int Id { get; set; }

        [DmColumn("total", precision: 10, scale: 2)]
        public decimal Total { get; set; }
    }

    private static async Task AssertNothingToDoAsync<T>(IDbConnection db)
    {
        var plan = await db.GetTableReconciliationPlanAsync<T>(applySafeAlterations: true, applyDrops: true);
        Assert.False(plan.HasChanges, string.Join("; ", plan.ProviderElementChanges));
        Assert.Empty(plan.Drift);
    }

    protected static async Task<List<string>> GetNotesAsync(IDbConnection db) =>
        (await db.QueryAsync<string>("SELECT note FROM tr_audit ORDER BY id")).AsList();

    protected static async Task ResetTriggerTablesAsync(IDbConnection db)
    {
        await db.DropTableIfExistsAsync(null, "tr_ledger");
        await db.DropTableIfExistsAsync(null, "tr_orders");
        await db.DropTableIfExistsAsync(null, "tr_audit");
        await db.CreateTableIfNotExistsAsync<TrAudit>();
    }

    [DmTable(null, "tr_audit")]
    public class TrAudit
    {
        [DmColumn("id", isPrimaryKey: true, isAutoIncrement: true)]
        public int Id { get; set; }

        [DmColumn("order_id")]
        public int OrderId { get; set; }

        [DmColumn("note", length: 100)]
        public string Note { get; set; } = string.Empty;
    }

    [DmTable(null, "tr_orders")]
    [DmPostgreSqlTrigger("tr_status", DmPostgreSqlTriggerTiming.After, DmPostgreSqlTriggerEvents.Update, "INSERT INTO {schema}.tr_audit (order_id, note) VALUES (NEW.id, 'it''s ' || NEW.status)", When = "OLD.status <> NEW.status")]
    [DmSqlServerTrigger("tr_status", DmSqlServerTriggerTiming.After, DmSqlServerTriggerEvents.Update, "INSERT INTO {schema}.tr_audit (order_id, note) SELECT i.id, 'it''s ' + i.status FROM inserted i JOIN deleted d ON d.id = i.id WHERE d.status <> i.status")]
    [DmMySqlTrigger("tr_status", DmMySqlTriggerTiming.After, DmMySqlTriggerEvents.Update, "IF OLD.status <> NEW.status THEN INSERT INTO tr_audit (order_id, note) VALUES (NEW.id, CONCAT('it''s ', NEW.status)); END IF")]
    [DmSqliteTrigger("tr_status", DmSqliteTriggerTiming.After, DmSqliteTriggerEvent.Update, "INSERT INTO tr_audit (order_id, note) VALUES (NEW.id, 'it''s ' || NEW.status)", When = "OLD.status <> NEW.status")]
    public class TrOrder1
    {
        [DmColumn("id", isPrimaryKey: true)]
        public int Id { get; set; }

        [DmColumn("status", length: 20)]
        public string Status { get; set; } = string.Empty;

        [DmColumn("total", precision: 10, scale: 2)]
        public decimal Total { get; set; }
    }

    [DmTable(null, "tr_orders")]
    [DmPostgreSqlTrigger("tr_status", DmPostgreSqlTriggerTiming.After, DmPostgreSqlTriggerEvents.Update, "INSERT INTO {schema}.tr_audit (order_id, note) VALUES (NEW.id, 'now ' || NEW.status)", When = "OLD.status <> NEW.status")]
    [DmSqlServerTrigger("tr_status", DmSqlServerTriggerTiming.After, DmSqlServerTriggerEvents.Update, "INSERT INTO {schema}.tr_audit (order_id, note) SELECT i.id, 'now ' + i.status FROM inserted i JOIN deleted d ON d.id = i.id WHERE d.status <> i.status")]
    [DmMySqlTrigger("tr_status", DmMySqlTriggerTiming.After, DmMySqlTriggerEvents.Update, "IF OLD.status <> NEW.status THEN INSERT INTO tr_audit (order_id, note) VALUES (NEW.id, CONCAT('now ', NEW.status)); END IF")]
    [DmSqliteTrigger("tr_status", DmSqliteTriggerTiming.After, DmSqliteTriggerEvent.Update, "INSERT INTO tr_audit (order_id, note) VALUES (NEW.id, 'now ' || NEW.status)", When = "OLD.status <> NEW.status")]
    public class TrOrder1Changed
    {
        [DmColumn("id", isPrimaryKey: true)]
        public int Id { get; set; }

        [DmColumn("status", length: 20)]
        public string Status { get; set; } = string.Empty;

        [DmColumn("total", precision: 10, scale: 2)]
        public decimal Total { get; set; }
    }

    [DmTable(null, "tr_orders")]
    [DmPostgreSqlTrigger("tr_status", DmPostgreSqlTriggerTiming.After, DmPostgreSqlTriggerEvents.Update, "INSERT INTO INTO {schema}.tr_audit (order_id, note) VALUES (NEW.id, 'now ' || NEW.status)", When = "OLD.status <> NEW.status")]
    [DmSqlServerTrigger("tr_status", DmSqlServerTriggerTiming.After, DmSqlServerTriggerEvents.Update, "INSERT INTO INTO {schema}.tr_audit (order_id, note) SELECT i.id, 'now ' + i.status FROM inserted i JOIN deleted d ON d.id = i.id WHERE d.status <> i.status")]
    [DmMySqlTrigger("tr_status", DmMySqlTriggerTiming.After, DmMySqlTriggerEvents.Update, "IF OLD.status <> NEW.status THEN INSERT INTO INTO tr_audit (order_id, note) VALUES (NEW.id, CONCAT('now ', NEW.status)); END IF")]
    [DmSqliteTrigger("tr_status", DmSqliteTriggerTiming.After, DmSqliteTriggerEvent.Update, "INSERT INTO INTO tr_audit (order_id, note) VALUES (NEW.id, 'now ' || NEW.status)", When = "OLD.status <> NEW.status")]
    public class TrBroken
    {
        [DmColumn("id", isPrimaryKey: true)]
        public int Id { get; set; }

        [DmColumn("status", length: 20)]
        public string Status { get; set; } = string.Empty;

        [DmColumn("total", precision: 10, scale: 2)]
        public decimal Total { get; set; }
    }

    [DmTable(null, "tr_orders")]
    [DmPostgreSqlTrigger("tr_state", DmPostgreSqlTriggerTiming.After, DmPostgreSqlTriggerEvents.Update, "INSERT INTO {schema}.tr_audit (order_id, note) VALUES (NEW.id, 'state ' || NEW.state)", When = "OLD.state <> NEW.state", PreviousNames = ["tr_status"])]
    [DmSqlServerTrigger("tr_state", DmSqlServerTriggerTiming.After, DmSqlServerTriggerEvents.Update, "INSERT INTO {schema}.tr_audit (order_id, note) SELECT i.id, 'state ' + i.state FROM inserted i JOIN deleted d ON d.id = i.id WHERE d.state <> i.state", PreviousNames = ["tr_status"])]
    [DmMySqlTrigger("tr_state", DmMySqlTriggerTiming.After, DmMySqlTriggerEvents.Update, "IF OLD.state <> NEW.state THEN INSERT INTO tr_audit (order_id, note) VALUES (NEW.id, CONCAT('state ', NEW.state)); END IF", PreviousNames = ["tr_status"])]
    [DmSqliteTrigger("tr_state", DmSqliteTriggerTiming.After, DmSqliteTriggerEvent.Update, "INSERT INTO tr_audit (order_id, note) VALUES (NEW.id, 'state ' || NEW.state)", When = "OLD.state <> NEW.state", PreviousNames = ["tr_status"])]
    public class TrOrder2
    {
        [DmColumn("id", isPrimaryKey: true)]
        public int Id { get; set; }

        [DmColumn("state", length: 20, PreviousNames = ["status"])]
        public string Status { get; set; } = string.Empty;

        [DmColumn("total", precision: 10, scale: 2)]
        public decimal Total { get; set; }
    }

    [DmTable(null, "tr_orders")]
    public class TrOrder3
    {
        [DmColumn("id", isPrimaryKey: true)]
        public int Id { get; set; }

        [DmColumn("status", length: 20, PreviousNames = ["state"])]
        public string Status { get; set; } = string.Empty;

        [DmColumn("total", precision: 10, scale: 2)]
        public decimal Total { get; set; }
    }

    [DmTable(null, "tr_orders")]
    [DmPostgreSqlDroppedTriggers("tr_state")]
    [DmSqlServerDroppedTriggers("tr_state")]
    [DmMySqlDroppedTriggers("tr_state")]
    [DmSqliteDroppedTriggers("tr_state")]
    public class TrOrder4
    {
        [DmColumn("id", isPrimaryKey: true)]
        public int Id { get; set; }

        [DmColumn("status", length: 20, PreviousNames = ["state"])]
        public string Status { get; set; } = string.Empty;

        [DmColumn("total", precision: 10, scale: 2)]
        public decimal Total { get; set; }
    }
}

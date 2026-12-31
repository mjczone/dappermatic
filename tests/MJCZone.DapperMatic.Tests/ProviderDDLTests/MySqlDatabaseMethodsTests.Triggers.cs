using Dapper;
using MJCZone.DapperMatic.Models;

namespace MJCZone.DapperMatic.Tests.ProviderDDLTests;

/// <summary>
/// The options of triggers on MySQL and MariaDB. Both run these tests.
/// </summary>
public abstract partial class MySqlDatabaseMethodsTests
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

    private async Task<MySqlConnector.MySqlConnection> OpenMySqlConnectorAsync()
    {
        var other = new MySqlConnector.MySqlConnection($"{SessionConnectionString};AllowPublicKeyRetrieval=True");
        await other.OpenAsync();
        return other;
    }

    [Fact]
    public async Task A_trigger_that_the_driver_cannot_send_is_not_dropped_Async()
    {
        using var db = await OpenConnectionAsync();
        using var allowed = await OpenMySqlConnectorAsync();
        const DmMySqlTriggerTiming before = DmMySqlTriggerTiming.Before;
        const DmMySqlTriggerEvents update = DmMySqlTriggerEvents.Update;
        await CreateOptionsTableAsync(allowed, new DmMySqlTrigger("t1", before, update, "SET @last_id = NEW.id; SET NEW.kind = 'k'"));
        var changed = new DmMySqlTrigger("t1", before, update, "SET NEW.kind = 'x'");

        // Neither the old text nor the text of a rename could be sent again
        var error = await Assert.ThrowsAsync<InvalidOperationException>(() => db.MySql().AlterTriggerIfExistsAsync(null, "tg_all", changed));
        Assert.Contains("AllowUserVariables", error.Message);
        await Assert.ThrowsAsync<InvalidOperationException>(() => db.MySql().RenameTriggerIfExistsAsync(null, "tg_all", "t1", "t2"));
        await Assert.ThrowsAsync<InvalidOperationException>(() => db.ReconcileTableAsync(OptionsTable(changed), applySafeAlterations: true));
        Assert.Equal(["t1"], await db.MySql().GetTriggerNamesAsync(null, "tg_all"));
        Assert.True(await allowed.MySql().RenameTriggerIfExistsAsync(null, "tg_all", "t1", "t2"));

        // Nor is one dropped when the new one beside it could be refused. A comment can be empty.
        await allowed.ExecuteAsync("DROP TRIGGER t2");
        await allowed.ExecuteAsync("CREATE TRIGGER t2 BEFORE UPDATE ON tg_all FOR EACH ROW BEGIN\n--\nSET @last_id = NEW.id;\nEND");
        var replacing = OptionsTable(new DmMySqlTrigger("t3", before, update, "SET NEW.nothing = 1"));
        replacing.ProviderElements.Add(new DmDroppedTrigger(DbProviderType.MySql, "t2"));
        error = await Assert.ThrowsAsync<InvalidOperationException>(() => db.ReconcileTableAsync(replacing, applySafeAlterations: true, applyDrops: true));
        Assert.Contains("AllowUserVariables", error.Message);
        Assert.Equal(["t2"], await db.MySql().GetTriggerNamesAsync(null, "tg_all"));

        // These are not user variables
        await db.ExecuteAsync("DROP TRIGGER t2");
        await db.ExecuteAsync("CREATE TRIGGER t1 BEFORE UPDATE ON tg_all FOR EACH ROW BEGIN\n# @a\nSET NEW.kind = CONCAT('@b', @@session.sql_safe_updates); END");
        Assert.True(await db.MySql().AlterTriggerIfExistsAsync(null, "tg_all", changed));
        await db.DropTableIfExistsAsync(null, "tg_all");
    }

    [Fact]
    public async Task A_trigger_survives_when_the_one_after_it_moves_to_another_event_Async()
    {
        using var db = await OpenMySqlConnectorAsync();
        const DmMySqlTriggerTiming before = DmMySqlTriggerTiming.Before;
        const DmMySqlTriggerEvents update = DmMySqlTriggerEvents.Update;
        DmMySqlTrigger Add(string name, string text, DmMySqlTriggerEvents events = update, params string[] previous) =>
            new(name, before, events, $"SET NEW.name = CONCAT(NEW.name, '{text}')", previousNames: previous);
        await CreateOptionsTableAsync(db, Add("t1", "1"), Add("t2", "2"), Add("t3", "3"));
        await db.ReconcileTableAsync(
            OptionsTable(Add("t2b", "2", DmMySqlTriggerEvents.Insert, "t2"), Add("t1", "x"), Add("t3", "3")),
            applySafeAlterations: true
        );
        await db.ExecuteAsync("INSERT INTO tg_all (id, name) VALUES (1, 'n')");
        Assert.Equal("n2", await db.ExecuteScalarAsync<string>("SELECT name FROM tg_all"));
        await db.ExecuteAsync("UPDATE tg_all SET name = 'n'");
        Assert.Equal("nx3", await db.ExecuteScalarAsync<string>("SELECT name FROM tg_all"));

        // The number of MariaDB's error makes this driver close the connection. The old trigger comes back all the same.
        await Assert.ThrowsAnyAsync<Exception>(
            () => new WrongPlaceMethods().AlterTriggerIfExistsAsync(db, null, "tg_all", Add("t1", "y"))
        );
        Assert.Equal(System.Data.ConnectionState.Open, db.State);
        await db.ExecuteAsync("UPDATE tg_all SET name = 'n'");
        Assert.Equal("nx3", await db.ExecuteScalarAsync<string>("SELECT name FROM tg_all"));
        await db.DropTableIfExistsAsync(null, "tg_all");
    }

    private sealed class WrongPlaceMethods : Providers.MySql.MySqlMethods
    {
        protected override string SqlCreateTrigger(string? schemaName, string tableName, DmMySqlTrigger trigger, string? nextTriggerName) =>
            base.SqlCreateTrigger(schemaName, tableName, trigger, "t_missing");
    }

    [Fact]
    public async Task A_declared_trigger_follows_a_renamed_or_dropped_column_Async()
    {
        using var db = await OpenConnectionAsync();
        DmMySqlTrigger Set(string column) =>
            new("t1", DmMySqlTriggerTiming.Before, DmMySqlTriggerEvents.Update, $"SET NEW.{column} = 'k'");
        await CreateOptionsTableAsync(db, Set("kind"));
        await db.ExecuteAsync("INSERT INTO tg_all (id, name) VALUES (1, 'n')");

        // Without applySafeAlterations a difference is only drift, but a write to this table would fail
        var renamed = OptionsTable(Set("sort"));
        renamed.Columns[2].ColumnName = "sort";
        renamed.Columns[2].PreviousNames = ["kind"];
        await db.ReconcileTableAsync(renamed);
        await db.ExecuteAsync("UPDATE tg_all SET name = 'm'");
        Assert.Equal("k", await db.ExecuteScalarAsync<string>("SELECT sort FROM tg_all"));

        var dropped = OptionsTable(Set("name"));
        dropped.Columns.RemoveAt(2);
        dropped.DroppedColumns = ["sort"];
        await db.ReconcileTableAsync(dropped, applyDrops: true);
        await db.ExecuteAsync("UPDATE tg_all SET name = 'm'");
        Assert.Equal("k", await db.ExecuteScalarAsync<string>("SELECT name FROM tg_all"));

        // Another difference is still only reported
        await db.ReconcileTableAsync(OptionsTable(new DmMySqlTrigger("t1", DmMySqlTriggerTiming.Before, DmMySqlTriggerEvents.Update, "SET NEW.name = 'z'")));
        await db.ExecuteAsync("UPDATE tg_all SET name = 'm'");
        Assert.Equal("k", await db.ExecuteScalarAsync<string>("SELECT name FROM tg_all"));
        await db.DropTableIfExistsAsync(null, "tg_all");
    }

    [Fact]
    public async Task A_declared_rename_keeps_the_sql_mode_of_a_trigger_Async()
    {
        using var db = await OpenConnectionAsync();
        await CreateOptionsTableAsync(db);
        var mode = await db.ExecuteScalarAsync<string>("SELECT @@sql_mode");
        await db.ExecuteAsync("SET SESSION sql_mode = 'ANSI_QUOTES,PIPES_AS_CONCAT'");
        await db.ExecuteAsync("CREATE TRIGGER t1 BEFORE UPDATE ON tg_all FOR EACH ROW BEGIN\nSET NEW.\"name\" = NEW.\"name\" || '!'\n; END");
        await db.ExecuteAsync("SET SESSION sql_mode = ''");
        var stored = (DmMySqlTrigger)(await db.MySql().GetTriggerAsync(null, "tg_all", "t1"))!;
        await db.ReconcileTableAsync(
            OptionsTable(new DmMySqlTrigger("t2", stored.Timing, stored.Events, stored.Body!, previousNames: ["t1"])),
            applySafeAlterations: true
        );
        Assert.Equal(string.Empty, await db.ExecuteScalarAsync<string>("SELECT @@sql_mode"));
        await db.ExecuteAsync("INSERT INTO tg_all (id, name) VALUES (1, 'n')");
        await db.ExecuteAsync("UPDATE tg_all SET name = 'n'");
        Assert.Equal("n!", await db.ExecuteScalarAsync<string>("SELECT name FROM tg_all"));
        Assert.Equal(["t2"], await db.MySql().GetTriggerNamesAsync(null, "tg_all"));
        await db.ExecuteAsync("SET SESSION sql_mode = @mode", new { mode });
        await db.DropTableIfExistsAsync(null, "tg_all");
    }
}

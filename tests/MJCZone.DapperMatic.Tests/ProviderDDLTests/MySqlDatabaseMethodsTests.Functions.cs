using Dapper;
using MJCZone.DapperMatic.DataAnnotations;
using MJCZone.DapperMatic.Models;

namespace MJCZone.DapperMatic.Tests.ProviderDDLTests;

public abstract partial class MySqlDatabaseMethodsTests
{
    [Fact]
    protected virtual async Task Every_option_of_a_function_comes_back_from_the_database_Async()
    {
        using var db = await OpenConnectionAsync();
        await AssertFunctionsRoundTripAsync(
            db,
            db.MySql(),
            new(null, "fn_full_name", "varchar(100)", "RETURN CONCAT(a, ' it\\'s ', b)", "a varchar(40), b varchar(40)",
                isDeterministic: true, dataAccess: DmMySqlFunctionDataAccess.NoSql, isSecurityInvoker: true, comment: "it's a \\ name"),
            new(null, "fn_block", "int", "DECLARE x int DEFAULT 1;\nSET x = x + n;\nRETURN x;", "n int", dataAccess: DmMySqlFunctionDataAccess.ReadsSqlData),
            new(null, "fn_kind", "enum('a)','b')", "RETURN 'b'", "k enum('x)','y')", dataAccess: DmMySqlFunctionDataAccess.ModifiesSqlData),
            new(null, "fn_plain", "decimal(10,2)", "BEGIN RETURN 1.5; END")
        );
        Assert.Equal("a it's b", await db.ExecuteScalarAsync<string>("SELECT fn_full_name('a', 'b')"));
        Assert.Equal(6, await db.ExecuteScalarAsync<int>("SELECT fn_block(5)"));
        foreach (var name in await db.MySql().GetFunctionNamesAsync(null, "fn_*"))
        {
            await db.MySql().DropFunctionIfExistsAsync(null, name);
        }
    }

    [Fact]
    protected virtual async Task Functions_can_be_changed_renamed_and_dropped_Async()
    {
        using var db = await OpenConnectionAsync();
        await AssertFunctionCrudAsync<DmMySqlTrigger, DmMySqlFunction, Twice>(
            db.MySql(),
            new(null, "fn_twice", "bigint", "RETURN m * 3", "m int", isDeterministic: true),
            new(null, "fn_twice", "int", "RETURN FROM WHERE", "m int"),
            name => db.ExecuteScalarAsync<int>($"SELECT {name}(5)")
        );
    }

    [DmMySqlFunction("fn_twice", "int", "RETURN n * 2", parameters: "n int", isDeterministic: true)]
    public class Twice { }

    [Fact]
    protected virtual async Task A_function_keeps_its_owner_and_sql_mode_Async()
    {
        using var admin = await OpenServerAdminConnectionAsync();
        Assert.NotNull(admin);
        using var db = await OpenConnectionAsync();
        await admin.ExecuteAsync($"USE `{db.Database}`");
        foreach (var name in new[] { "fn_mode", "fn_mode2" })
        {
            await db.MySql().DropFunctionIfExistsAsync(null, name);
        }

        // In this mode, the text in double quotes is a name, and || joins texts
        await admin.ExecuteAsync("SET SESSION sql_mode = 'ANSI_QUOTES,PIPES_AS_CONCAT'");
        await admin.ExecuteAsync("CREATE DEFINER='root'@'localhost' FUNCTION fn_mode(\"a\" varchar(9)) RETURNS varchar(20) DETERMINISTIC SQL SECURITY INVOKER RETURN \"a\" || '!'");
        await admin.ExecuteAsync("SET SESSION sql_mode = ''");
        Assert.True(await admin.MySql().RenameFunctionIfExistsAsync(null, "fn_mode", "fn_mode2"));
        Assert.Equal("", await admin.ExecuteScalarAsync<string>("SELECT @@sql_mode"));
        Assert.Equal("x!", await admin.ExecuteScalarAsync<string>("SELECT fn_mode2('x')"));
        async Task<string?> GetOwnerAsync() =>
            await admin.ExecuteScalarAsync<string>("SELECT DEFINER FROM INFORMATION_SCHEMA.ROUTINES WHERE ROUTINE_SCHEMA = DATABASE() AND ROUTINE_NAME = 'fn_mode2'");
        Assert.Equal("root@localhost", await GetOwnerAsync());
        Assert.True(await admin.MySql().AlterFunctionIfExistsAsync(new DmMySqlFunction(null, "fn_mode2", "int", "RETURN 1", isDeterministic: true)));
        Assert.Equal("root@localhost", await GetOwnerAsync());
        await admin.MySql().DropFunctionIfExistsAsync(null, "fn_mode2");

        // A trigger is never lost to a user who may not create one for its account
        await ResetTriggerTablesAsync(db);
        await db.DropTableIfExistsAsync(null, "tg_all");
        await db.CreateTableIfNotExistsAsync(OptionsTable());
        await admin.ExecuteAsync("CREATE DEFINER='root'@'localhost' TRIGGER tg_mode BEFORE UPDATE ON tg_all FOR EACH ROW SET NEW.kind = 'a'");
        var changed = new DmMySqlTrigger("tg_mode", DmMySqlTriggerTiming.Before, DmMySqlTriggerEvents.Update, "SET NEW.kind = 'b'");
        await admin.ExecuteAsync("DROP USER IF EXISTS 'tg_user'@'%'; CREATE USER 'tg_user'@'%' IDENTIFIED BY 'Tg_user_1!'; GRANT ALL ON *.* TO 'tg_user'@'%'");
        await admin.ExecuteAsync("REVOKE SUPER ON *.* FROM 'tg_user'@'%'");
        var version = await db.ExecuteScalarAsync<string>("SELECT VERSION()");
        foreach (
            var privilege in version!.Contains("MariaDB", StringComparison.Ordinal) ? ["SET USER"]
                : version.StartsWith("5.", StringComparison.Ordinal) ? Array.Empty<string>()
                : version.StartsWith("8.0", StringComparison.Ordinal) ? ["SET_USER_ID"]
                : ["SET_ANY_DEFINER"]
        )
        {
            await admin.ExecuteAsync($"REVOKE {privilege} ON *.* FROM 'tg_user'@'%'");
        }

        var connectionString = new MySqlConnector.MySqlConnectionStringBuilder(db.ConnectionString)
        {
            UserID = "tg_user",
            Password = "Tg_user_1!",
            AllowPublicKeyRetrieval = true,
        };
        using (var other = new MySqlConnector.MySqlConnection(connectionString.ConnectionString))
        {
            await other.OpenAsync();
            await Assert.ThrowsAnyAsync<System.Data.Common.DbException>(() => other.MySql().AlterTriggerIfExistsAsync(null, "tg_all", changed));
            await Assert.ThrowsAnyAsync<System.Data.Common.DbException>(() => other.MySql().RenameTriggerIfExistsAsync(null, "tg_all", "tg_mode", "tg_mode2"));
        }

        Assert.Equal(["tg_mode"], await admin.MySql().GetTriggerNamesAsync(null, "tg_all"));
        Assert.True(await admin.MySql().AlterTriggerIfExistsAsync(null, "tg_all", changed));
        Assert.Contains("root`@`localhost", await admin.ExecuteScalarAsync<string>("SELECT CONCAT(REPLACE(DEFINER, '@', '`@`')) FROM INFORMATION_SCHEMA.TRIGGERS WHERE TRIGGER_NAME = 'tg_mode'"));
        await admin.ExecuteAsync("DROP USER 'tg_user'@'%'");
        await db.DropTableIfExistsAsync(null, "tg_all");
    }

    [Fact]
    protected virtual async Task A_function_keeps_its_permissions_Async()
    {
        using var admin = await OpenServerAdminConnectionAsync();
        Assert.NotNull(admin);
        using var db = await OpenConnectionAsync();
        await admin.ExecuteAsync($"USE `{db.Database}`");
        foreach (var name in new[] { "fn_grants", "fn_grants2" })
        {
            await admin.MySql().DropFunctionIfExistsAsync(null, name);
        }

        await admin.ExecuteAsync("DROP USER IF EXISTS 'fn_reader'@'%', 'fn_editor'@'%'");
        await admin.ExecuteAsync("CREATE USER 'fn_reader'@'%' IDENTIFIED BY 'Fn_user_1!'; CREATE USER 'fn_editor'@'%' IDENTIFIED BY 'Fn_user_1!'");
        await admin.MySql().CreateFunctionIfNotExistsAsync(new DmMySqlFunction(null, "fn_grants", "int", "RETURN 1", isDeterministic: true));
        await admin.ExecuteAsync("GRANT EXECUTE ON FUNCTION fn_grants TO 'fn_reader'@'%' WITH GRANT OPTION");
        async Task<string?> GetGrantsAsync(string function) =>
            await admin.ExecuteScalarAsync<string>(
                "SELECT GROUP_CONCAT(User, ' ', CONCAT(Proc_priv)) FROM mysql.procs_priv WHERE Routine_name = @function AND User LIKE 'fn@_%' ESCAPE '@'",
                new { function }
            );
        var grants = await GetGrantsAsync("fn_grants");
        Assert.Contains("fn_reader Execute", grants);

        Assert.True(await admin.MySql().AlterFunctionIfExistsAsync(new DmMySqlFunction(null, "fn_grants", "int", "RETURN 2", isDeterministic: true)));
        Assert.Equal(grants, await GetGrantsAsync("fn_grants"));
        Assert.True(await admin.MySql().RenameFunctionIfExistsAsync(null, "fn_grants", "fn_grants2"));
        Assert.Equal(grants, await GetGrantsAsync("fn_grants2"));
        Assert.Null(await GetGrantsAsync("fn_grants"));

        // A user who sees the permissions but cannot give them changes nothing
        await admin.ExecuteAsync($"GRANT ALL ON `{db.Database}`.* TO 'fn_editor'@'%'; GRANT SELECT ON mysql.* TO 'fn_editor'@'%'");
        var connectionString = new MySqlConnector.MySqlConnectionStringBuilder(db.ConnectionString)
        {
            UserID = "fn_editor",
            Password = "Fn_user_1!",
            Pooling = false, // A pooled connection keeps the permissions that it started with
            AllowPublicKeyRetrieval = true,
        };
        await admin.ExecuteAsync("SET GLOBAL log_bin_trust_function_creators = 1");
        using (var editor = new MySqlConnector.MySqlConnection(connectionString.ConnectionString))
        {
            await editor.OpenAsync();
            await Assert.ThrowsAnyAsync<System.Data.Common.DbException>(
                () => editor.MySql().AlterFunctionIfExistsAsync(new DmMySqlFunction(null, "fn_grants2", "int", "RETURN 3", isDeterministic: true))
            );
            await Assert.ThrowsAnyAsync<System.Data.Common.DbException>(() => editor.MySql().RenameFunctionIfExistsAsync(null, "fn_grants2", "fn_grants"));
        }

        Assert.Equal(2, await admin.ExecuteScalarAsync<int>("SELECT fn_grants2()"));
        Assert.Equal(["fn_grants2"], await admin.MySql().GetFunctionNamesAsync(null, "fn_grants*"));
        Assert.Empty(await admin.MySql().GetFunctionNamesAsync(null, "dm_*"));
        Assert.Equal(grants, await GetGrantsAsync("fn_grants2"));

        // Nor when they are those of the account that the function runs as, which could not run it without them
        await admin.ExecuteAsync("REVOKE EXECUTE, GRANT OPTION ON FUNCTION fn_grants2 FROM 'fn_reader'@'%'");
        await admin.ExecuteAsync("DROP FUNCTION fn_grants2; CREATE DEFINER='fn_reader'@'%' FUNCTION fn_grants2() RETURNS int DETERMINISTIC RETURN 1");
        await admin.ExecuteAsync("GRANT EXECUTE, ALTER ROUTINE ON FUNCTION fn_grants2 TO 'fn_reader'@'%'; GRANT ALL ON *.* TO 'fn_editor'@'%'");
        using (var editor = new MySqlConnector.MySqlConnection(connectionString.ConnectionString))
        {
            await editor.OpenAsync();
            await Assert.ThrowsAnyAsync<System.Data.Common.DbException>(
                () => editor.MySql().AlterFunctionIfExistsAsync(new DmMySqlFunction(null, "fn_grants2", "int", "RETURN 3", isDeterministic: true))
            );
        }

        Assert.Equal(1, await admin.ExecuteScalarAsync<int>("SELECT fn_grants2()"));
        Assert.True(await admin.MySql().AlterFunctionIfExistsAsync(new DmMySqlFunction(null, "fn_grants2", "int", "RETURN 3", isDeterministic: true)));
        Assert.Equal(3, await admin.ExecuteScalarAsync<int>("SELECT fn_grants2()"));
        await admin.MySql().DropFunctionIfExistsAsync(null, "fn_grants2");
        await admin.ExecuteAsync("DROP USER 'fn_reader'@'%', 'fn_editor'@'%'");
    }

    [Fact]
    protected virtual async Task A_comment_can_end_the_parameters_of_a_function_Async()
    {
        using var db = await OpenConnectionAsync();
        await db.MySql().DropFunctionIfExistsAsync(null, "fn_comment");
        Assert.True(await db.MySql().CreateFunctionIfNotExistsAsync(new DmMySqlFunction(null, "fn_comment", "int # result", "RETURN n + 1", "n int -- a number", isDeterministic: true)));
        Assert.Equal(6, await db.ExecuteScalarAsync<int>("SELECT fn_comment(5)"));
        await db.MySql().DropFunctionIfExistsAsync(null, "fn_comment");
    }
}

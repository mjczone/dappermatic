using Dapper;
using MJCZone.DapperMatic.DataAnnotations;
using MJCZone.DapperMatic.Models;

namespace MJCZone.DapperMatic.Tests.ProviderDDLTests;

public abstract partial class SqlServerDatabaseMethodsTests<TDatabaseFixture>
{
    [Fact]
    protected virtual async Task Every_option_of_a_function_comes_back_from_the_database_Async()
    {
        using var db = await OpenConnectionAsync();
        await InitFreshSchemaAsync(db, "my_app");
        await AssertFunctionsRoundTripAsync(
            db,
            db.SqlServer(),
            new("my_app", "fn_full_name", "nvarchar(100)", "-- returns it's name (\nRETURN @a + N' ' + @b;", "@a nvarchar(40), @b nvarchar(40) = N'x)'",
                isSchemaBound: true, returnsNullOnNullInput: true),
            new("my_app", "fn_query", "TABLE", "SELECT id FROM (VALUES (1), (2)) v (id) WHERE id >= @from", "@from int", isSchemaBound: true),
            new("my_app", "fn_table", "@result TABLE (id int, name nvarchar(10))", "INSERT INTO @result VALUES (1, N'a');\nRETURN;"),
            new("my_app", "fn_owner", "sysname", "RETURN USER_NAME();", executeAs: "OWNER"),
            new("my_app", "fn_user", "sysname", "RETURN USER_NAME();", executeAs: "guest")
        );
        Assert.Equal(2, await db.ExecuteScalarAsync<int>("SELECT COUNT(*) FROM my_app.fn_query(1)"));
        Assert.Equal(1, await db.ExecuteScalarAsync<int>("SELECT id FROM my_app.fn_table()"));
        Assert.Equal("guest", await db.ExecuteScalarAsync<string>("SELECT my_app.fn_user()"));

        // Written by hand, in other ways
        await db.ExecuteAsync("create /* ( */ function my_app.fn_hand() returns table return select 1 as [as];");
        await db.ExecuteAsync("create function my_app.fn_hand2(@a as decimal(5, 2)) returns decimal(5, 2) begin return @a end");
        var stored = await db.SqlServer().GetFunctionAsync("my_app", "fn_hand");
        Assert.Equal(("TABLE", "select 1 as [as]"), (stored!.Returns.ToUpperInvariant(), stored.Body));
        stored = await db.SqlServer().GetFunctionAsync("my_app", "fn_hand2");
        Assert.Equal(("@a as decimal(5, 2)", "decimal(5, 2)", "return @a"), (stored!.Parameters, stored.Returns, stored.Body));
    }

    [Fact]
    protected virtual async Task Functions_can_be_changed_renamed_and_dropped_Async()
    {
        using var db = await OpenConnectionAsync();
        await AssertFunctionCrudAsync<DmSqlServerTrigger, DmSqlServerFunction, Twice>(
            db.SqlServer(),
            new(null, "fn_twice", "bigint", "RETURN @m * 3", "@m int"),
            new(null, "fn_twice", "int", "RETURN @nothing", "@m int"),
            name => db.ExecuteScalarAsync<int>($"SELECT dbo.{name}(5)")
        );

        // From a value to a table and back, and the old one stays when the new one is refused
        var methods = db.SqlServer();
        Assert.True(await methods.CreateFunctionIfNotExistsAsync<Twice>());
        Assert.True(await methods.AlterFunctionIfExistsAsync(new DmSqlServerFunction(null, "fn_twice", "TABLE", "SELECT @n AS n", "@n int")));
        await Assert.ThrowsAnyAsync<System.Data.Common.DbException>(
            () => methods.AlterFunctionIfExistsAsync(new DmSqlServerFunction(null, "fn_twice", "int", "RETURN @nothing"))
        );
        Assert.Equal(7, await db.ExecuteScalarAsync<int>("SELECT n FROM dbo.fn_twice(7)"));

        // Permissions stay when it is changed or renamed
        await methods.DropFunctionIfExistsAsync(null, "fn_seen");
        await db.ExecuteAsync("GRANT SELECT ON dbo.fn_twice TO guest");
        Assert.True(await methods.AlterFunctionIfExistsAsync(new DmSqlServerFunction(null, "fn_twice", "TABLE", "SELECT @n + 1 AS n", "@n int")));
        Assert.True(await methods.RenameFunctionIfExistsAsync<Twice>("fn_seen"));
        Assert.Equal(1, await db.ExecuteScalarAsync<int>("SELECT COUNT(*) FROM sys.database_permissions WHERE major_id = OBJECT_ID('dbo.fn_seen')"));
        Assert.Contains("fn_seen", await db.ExecuteScalarAsync<string>("SELECT OBJECT_DEFINITION(OBJECT_ID('dbo.fn_seen'))"));
        Assert.True(await methods.DropFunctionIfExistsAsync(null, "fn_seen"));
    }

    [DmSqlServerFunction("fn_twice", "int", "RETURN @n * 2", parameters: "@n int")]
    public class Twice { }

    [Fact]
    protected virtual async Task A_function_without_parentheses_around_its_query_can_be_read_Async()
    {
        using var db = await OpenConnectionAsync();
        await InitFreshSchemaAsync(db, "my_app");
        await db.ExecuteAsync("CREATE FUNCTION my_app.fn_bare() RETURNS TABLE AS RETURN SELECT 1 AS id");
        Assert.Equal("SELECT 1 AS id", (await db.SqlServer().GetFunctionAsync("my_app", "fn_bare"))!.Body);
        Assert.Equal("OWNER", new DmSqlServerFunction(null, "f", "int", "RETURN 1", executeAs: "owner").ExecuteAs);
        Assert.Null(new DmSqlServerTrigger("t", DmSqlServerTriggerTiming.After, DmSqlServerTriggerEvents.Insert, "RETURN", executeAs: "caller").ExecuteAs);
    }

    [Fact]
    protected virtual async Task A_comment_in_the_head_of_a_function_is_only_a_comment_Async()
    {
        using var db = await OpenConnectionAsync();
        await InitFreshSchemaAsync(db, "my_app");
        var methods = db.SqlServer();
        var function = new DmSqlServerFunction("my_app", "fn_comment", "int -- result", "RETURN @n + 1", "@n int -- a number");
        Assert.True(await methods.CreateFunctionIfNotExistsAsync(function));
        Assert.Equal(6, await db.ExecuteScalarAsync<int>("SELECT my_app.fn_comment(5)"));
        Assert.True(await methods.AlterFunctionIfExistsAsync(function));

        // The word INLINE is only an option when it is one
        await db.ExecuteAsync("CREATE FUNCTION my_app.fn_word() RETURNS int WITH /* not INLINE */ SCHEMABINDING AS BEGIN RETURN 1 END");
        Assert.Null((await methods.GetFunctionAsync("my_app", "fn_word"))!.OtherFeatures);
        Assert.True(await methods.RenameFunctionIfExistsAsync("my_app", "fn_word", "fn_word2"));
        if ((await db.GetDatabaseVersionAsync()).Major >= 15)
        {
            await db.ExecuteAsync("CREATE FUNCTION my_app.fn_inline() RETURNS int WITH INLINE = OFF AS BEGIN RETURN 1 END");
            Assert.Equal("INLINE", (await methods.GetFunctionAsync("my_app", "fn_inline"))!.OtherFeatures);
        }
    }
}

using Dapper;
using MJCZone.DapperMatic.DataAnnotations;
using MJCZone.DapperMatic.Models;

namespace MJCZone.DapperMatic.Tests.ProviderDDLTests;

public abstract partial class PostgreSqlDatabaseMethodsTests<TDatabaseFixture>
{
    [Fact]
    protected virtual async Task Every_option_of_a_function_comes_back_from_the_database_Async()
    {
        using var db = await OpenConnectionAsync();
        await InitFreshSchemaAsync(db, "my_app");
        await AssertFunctionsRoundTripAsync(
            db,
            db.PostgreSql(),
            new("my_app", "fn_full_name", "text", "SELECT a || ' ' || b", "a text, b text DEFAULT 'x)'",
                volatility: DmPostgreSqlFunctionVolatility.Immutable, isStrict: true, parallel: DmPostgreSqlFunctionParallel.Safe),
            new("my_app", "fn_rows", "TABLE(id integer, name text)", "BEGIN\n  -- it's $dm$ here\n  RETURN QUERY SELECT 1, 'a'::text;\nEND",
                language: "plpgsql", volatility: DmPostgreSqlFunctionVolatility.Stable),
            new("my_app", "fn_owner", "integer", "SELECT 1", isSecurityDefiner: true, searchPath: "my_app, pg_temp"),
            new("my_app", "fn_no_path", "integer", "SELECT 1", isSecurityDefiner: true, searchPath: "\"\""),
            new("my_app", "fn_parsed", "integer", "RETURN (1 + n)", "n integer", parallel: DmPostgreSqlFunctionParallel.Restricted),
            new("my_app", "fn_out", "record", "SELECT 1, 'a'", "OUT x integer, OUT y text")
        );
        Assert.Equal(1, await db.ExecuteScalarAsync<int>("SELECT id FROM my_app.fn_rows()"));
        Assert.Equal(6, await db.ExecuteScalarAsync<int>("SELECT my_app.fn_parsed(5)"));
    }

    [Fact]
    protected virtual async Task Functions_can_be_changed_renamed_and_dropped_Async()
    {
        using var db = await OpenConnectionAsync();
        await AssertFunctionCrudAsync<DmPostgreSqlTrigger, DmPostgreSqlFunction, Twice>(
            db.PostgreSql(),
            new(null, "fn_twice", "bigint", "SELECT m * 3::bigint", "m integer"),
            new(null, "fn_twice", "text", "SELECT nothing FROM nowhere", "m integer"),
            name => db.ExecuteScalarAsync<int>($"SELECT {name}(5)")
        );
    }

    [Fact]
    protected virtual async Task Functions_with_one_name_are_told_apart_by_their_parameters_Async()
    {
        using var db = await OpenConnectionAsync();
        await InitFreshSchemaAsync(db, "my_app");
        var methods = db.PostgreSql();
        Assert.True(await methods.CreateFunctionIfNotExistsAsync("my_app", "fn_size", "text", "SELECT 'int'", "a int"));
        Assert.True(await methods.CreateFunctionIfNotExistsAsync("my_app", "fn_size", "text", "SELECT 'text'", "a varchar(10), b text = 'x'"));
        Assert.False(await methods.CreateFunctionIfNotExistsAsync("my_app", "fn_size", "text", "SELECT 'other'", "renamed integer"));

        var error = await Assert.ThrowsAnyAsync<System.Data.Common.DbException>(() => methods.GetFunctionAsync("my_app", "fn_size"));
        Assert.Contains("(a integer)", error.Message);
        Assert.Equal("SELECT 'int'", (await methods.GetFunctionAsync("my_app", "fn_size(int)"))!.Body);
        Assert.Equal("SELECT 'text'", (await methods.GetFunctionAsync("my_app", "fn_size(varchar, text)"))!.Body);
        Assert.Null(await methods.GetFunctionAsync("my_app", "fn_size(uuid)"));
        Assert.Equal(["fn_size"], await methods.GetFunctionNamesAsync("my_app", "fn_size*"));

        // Only the one with the same types changes, and it keeps its permissions
        await db.ExecuteAsync("REVOKE ALL ON FUNCTION my_app.fn_size(int) FROM PUBLIC");
        Assert.True(await methods.AlterFunctionIfExistsAsync(new DmPostgreSqlFunction("my_app", "fn_size", "integer", "SELECT 4", "a int")));
        Assert.Equal(4, await db.ExecuteScalarAsync<int>("SELECT my_app.fn_size(1)"));
        Assert.Equal("text", await db.ExecuteScalarAsync<string>("SELECT my_app.fn_size('a', 'b')"));
        Assert.False(await db.ExecuteScalarAsync<bool>("SELECT has_function_privilege('pg_monitor', 'my_app.fn_size(int)', 'EXECUTE')"));

        Assert.True(await methods.DropFunctionIfExistsAsync("my_app", "fn_size(int)"));
        Assert.True(await methods.DropFunctionIfExistsAsync("my_app", "fn_size"));
    }

    [Fact]
    protected virtual async Task A_function_with_an_option_that_the_model_does_not_have_is_not_changed_Async()
    {
        using var db = await OpenConnectionAsync();
        var methods = db.PostgreSql();
        await methods.DropFunctionIfExistsAsync(null, "fn_cost");
        await db.ExecuteAsync("CREATE FUNCTION fn_cost() RETURNS int LANGUAGE sql COST 5 SET work_mem = '8MB' AS 'SELECT 1'");
        Assert.Equal("COST, SET work_mem", (await methods.GetFunctionAsync(null, "fn_cost"))!.OtherFeatures);
        await Assert.ThrowsAnyAsync<System.Data.Common.DbException>(
            () => methods.AlterFunctionIfExistsAsync(new DmPostgreSqlFunction(null, "fn_cost", "int", "SELECT 2"))
        );
        Assert.True(await methods.DropFunctionIfExistsAsync(null, "fn_cost"));
    }

    [DmPostgreSqlFunction("fn_twice", "integer", "SELECT n * 2", parameters: "n integer")]
    public class Twice { }

    [Fact]
    protected virtual async Task A_class_stands_for_the_function_with_its_parameters_Async()
    {
        using var db = await OpenConnectionAsync();
        await db.ExecuteAsync("DROP FUNCTION IF EXISTS fn_twice(int), fn_twice(text), fn_twice2(int)");
        var methods = db.PostgreSql();
        Assert.True(await methods.CreateFunctionIfNotExistsAsync(null, "fn_twice", "text", "SELECT t || t", "t text"));
        Assert.False(await methods.DoesFunctionExistAsync<Twice>());
        Assert.False(await methods.DropFunctionIfExistsAsync<Twice>());
        Assert.True(await methods.CreateFunctionIfNotExistsAsync<Twice>());
        Assert.Contains("int", (await methods.GetFunctionAsync<Twice>())!.Parameters);

        // Another type for the result means a new function, which belongs to the same role
        await db.ExecuteAsync(
            """
            DROP ROLE IF EXISTS fn_role; CREATE ROLE fn_role; GRANT ALL ON SCHEMA public TO fn_role; COMMENT ON FUNCTION fn_twice(int) IS 'it''s twice';
            ALTER FUNCTION fn_twice(int) OWNER TO fn_role; REVOKE ALL ON FUNCTION fn_twice(int) FROM PUBLIC
            """
        );
        Assert.True(await methods.AlterFunctionIfExistsAsync(new DmPostgreSqlFunction(null, "fn_twice", "bigint", "SELECT 2::bigint", "n int")));
        Assert.Equal("fn_role", await db.ExecuteScalarAsync<string>("SELECT pg_get_userbyid(proowner)::text FROM pg_proc WHERE oid = 'fn_twice(int)'::regprocedure"));
        Assert.Equal("it's twice", await db.ExecuteScalarAsync<string>("SELECT obj_description('fn_twice(int)'::regprocedure)"));
        Assert.False(await db.ExecuteScalarAsync<bool>("SELECT has_function_privilege('pg_monitor', 'fn_twice(int)', 'EXECUTE')"));

        Assert.True(await methods.RenameFunctionIfExistsAsync<Twice>("fn_twice2"));
        Assert.True(await methods.DoesFunctionExistAsync(null, "fn_twice(text)"));
        await db.ExecuteAsync("DROP FUNCTION fn_twice2(int), fn_twice(text); REVOKE ALL ON SCHEMA public FROM fn_role; DROP ROLE fn_role");
    }

    [Fact]
    protected virtual async Task Default_privileges_do_not_give_back_what_was_revoked_Async()
    {
        using var db = await OpenConnectionAsync();
        await InitFreshSchemaAsync(db, "my_app");
        var methods = db.PostgreSql();
        await db.ExecuteAsync(
            """
            DROP ROLE IF EXISTS dp_reader; CREATE ROLE dp_reader;
            CREATE FUNCTION my_app.dp_open() RETURNS int LANGUAGE sql AS 'SELECT 1';
            CREATE VIEW my_app.dp_view AS SELECT 1 AS a; CREATE VIEW my_app.dp_plain AS SELECT 1 AS a;
            CREATE MATERIALIZED VIEW my_app.dp_stored AS SELECT 1 AS a;
            GRANT SELECT ON my_app.dp_view TO pg_monitor; REVOKE INSERT ON my_app.dp_view FROM CURRENT_USER;
            ALTER DEFAULT PRIVILEGES IN SCHEMA my_app GRANT SELECT ON TABLES TO dp_reader;
            ALTER DEFAULT PRIVILEGES IN SCHEMA my_app GRANT EXECUTE ON FUNCTIONS TO dp_reader;
            CREATE FUNCTION my_app.dp_closed() RETURNS int LANGUAGE sql AS 'SELECT 1';
            REVOKE ALL ON FUNCTION my_app.dp_closed() FROM PUBLIC, dp_reader
            """
        );
        async Task<List<string>> GetPrivilegesAsync() =>
            (
                await db.QueryAsync<string>(
                    """
                    SELECT concat_ws(' ', c.relname, a.grantee::regrole, a.privilege_type)
                    FROM pg_class c CROSS JOIN LATERAL aclexplode(COALESCE(c.relacl, acldefault('r', c.relowner))) a WHERE c.relname LIKE 'dp\_%'
                    UNION ALL
                    SELECT concat_ws(' ', f.proname, a.grantee::regrole, a.privilege_type)
                    FROM pg_proc f CROSS JOIN LATERAL aclexplode(COALESCE(f.proacl, acldefault('f', f.proowner))) a WHERE f.proname LIKE 'dp\_%'
                    ORDER BY 1
                    """
                )
            ).AsList();
        var before = await GetPrivilegesAsync();

        foreach (var name in new[] { "dp_open", "dp_closed" })
        {
            Assert.True(await methods.AlterFunctionIfExistsAsync(new DmPostgreSqlFunction("my_app", name, "text", "SELECT 'x'")));
        }

        // Another column first means that the view is dropped
        Assert.True(await db.UpdateViewIfExistsAsync("my_app", "dp_view", "SELECT 2 AS b, 1 AS a"));
        Assert.True(await db.UpdateViewIfExistsAsync("my_app", "dp_plain", "SELECT 2 AS b, 1 AS a"));
        Assert.True(await methods.UpdateMaterializedViewIfExistsAsync("my_app", "dp_stored", "SELECT 2 AS b, 1 AS a"));
        Assert.Equal(before, await GetPrivilegesAsync());
        await db.ExecuteAsync("DROP SCHEMA my_app CASCADE; DROP OWNED BY dp_reader; DROP ROLE dp_reader");
    }

    [Fact]
    protected virtual async Task Names_with_capitals_do_not_get_a_second_object_Async()
    {
        using var db = await OpenConnectionAsync();
        await InitFreshSchemaAsync(db, "my_app");
        await db.ExecuteAsync(
            """
            CREATE VIEW my_app."MyView" AS SELECT 1 AS a; CREATE MATERIALIZED VIEW my_app."MyStored" AS SELECT 1 AS a;
            CREATE FUNCTION my_app."MyFunc"() RETURNS int LANGUAGE sql AS 'SELECT 1';
            DROP SCHEMA IF EXISTS "MyCaps", mycaps CASCADE; CREATE SCHEMA "MyCaps"; CREATE SCHEMA mycaps; CREATE VIEW "MyCaps".v AS SELECT 1 AS a
            """
        );
        async Task AssertRefusedAsync(Func<Task> change) =>
            Assert.Contains("My", (await Assert.ThrowsAnyAsync<System.Data.Common.DbException>(change)).Message);
        await AssertRefusedAsync(() => db.UpdateViewIfExistsAsync("my_app", "MyView", "SELECT 2 AS a"));
        await AssertRefusedAsync(() => db.UpdateViewIfExistsAsync("MyCaps", "v", "SELECT 2 AS a"));
        await db.ExecuteAsync("""DROP SCHEMA "MyCaps", mycaps CASCADE""");
        await AssertRefusedAsync(() => db.PostgreSql().UpdateMaterializedViewIfExistsAsync("my_app", "MyStored", "SELECT 2 AS a"));
        await AssertRefusedAsync(() => db.PostgreSql().AlterFunctionIfExistsAsync(new DmPostgreSqlFunction("my_app", "MyFunc", "int", "SELECT 2")));
        Assert.Equal(["MyView"], await db.GetViewNamesAsync("my_app"));
        Assert.Equal(["MyFunc"], await db.PostgreSql().GetFunctionNamesAsync("my_app", "my*"));
        await db.ExecuteAsync("DROP SCHEMA my_app CASCADE");
    }

    [Fact]
    protected virtual async Task A_comment_can_end_the_parameters_of_a_function_Async()
    {
        using var db = await OpenConnectionAsync();
        await InitFreshSchemaAsync(db, "my_app");
        var function = new DmPostgreSqlFunction("my_app", "fn_comment", "int -- result", "SELECT n + 1", "n int -- a number");
        Assert.True(await db.PostgreSql().CreateFunctionIfNotExistsAsync(function));
        Assert.True(await db.PostgreSql().AlterFunctionIfExistsAsync(function));
        Assert.Equal(6, await db.ExecuteScalarAsync<int>("SELECT my_app.fn_comment(5)"));
        await db.ExecuteAsync("DROP SCHEMA my_app CASCADE");
    }
}

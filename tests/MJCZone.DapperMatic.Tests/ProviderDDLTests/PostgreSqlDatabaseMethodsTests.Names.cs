using Dapper;

namespace MJCZone.DapperMatic.Tests.ProviderDDLTests;

public abstract partial class PostgreSqlDatabaseMethodsTests<TDatabaseFixture>
{
    /// <summary>
    /// DapperMatic writes names in lowercase, so it must not read one table and drop the other.
    /// </summary>
    [Fact]
    protected virtual async Task Dropping_a_table_ignores_one_that_differs_only_in_case_Async()
    {
        using var db = await OpenConnectionAsync();
        await InitFreshSchemaAsync(db, "my_app");
        await db.ExecuteAsync(
            """
            CREATE TABLE my_app."CaseItems" (id int CONSTRAINT ci_upper UNIQUE);
            CREATE TABLE my_app.caseitems (id int CONSTRAINT ci_lower UNIQUE)
            """
        );

        var lower = await db.GetTableAsync("my_app", "caseitems");
        Assert.Equal("ci_lower", Assert.Single(lower!.UniqueConstraints).ConstraintName);

        Assert.True(await db.DropTableIfExistsAsync("my_app", "CaseItems"));
        Assert.Equal(["CaseItems"], await db.GetTableNamesAsync("my_app"));
        Assert.Single((await db.GetTableAsync("my_app", "CaseItems"))!.UniqueConstraints);

        // Nothing has the name that DapperMatic writes now
        Assert.False(await db.DropTableIfExistsAsync("my_app", "CaseItems"));
        Assert.Equal(["CaseItems"], await db.GetTableNamesAsync("my_app"));
        await db.ExecuteAsync("""DROP TABLE my_app."CaseItems" """);
    }
}

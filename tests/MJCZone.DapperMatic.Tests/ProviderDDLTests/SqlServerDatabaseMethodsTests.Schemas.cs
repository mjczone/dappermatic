using System.Data;
using Dapper;

namespace MJCZone.DapperMatic.Tests.ProviderDDLTests;

public abstract partial class SqlServerDatabaseMethodsTests<TDatabaseFixture>
{
    [Fact]
    protected virtual async Task A_schema_cannot_be_renamed_Async()
    {
        using var db = await OpenConnectionAsync();
        await InitFreshSchemaAsync(db, "my_app");

        var error = await Assert.ThrowsAsync<NotSupportedException>(() =>
            db.RenameSchemaIfExistsAsync("my_app", "my_new_app")
        );
        Assert.Contains("TRANSFER", error.Message, StringComparison.Ordinal);
        Assert.True(await db.DoesSchemaExistAsync("my_app"));
        Assert.False(await db.DoesSchemaExistAsync("my_new_app"));
    }

    [Fact]
    protected virtual async Task Dropping_a_schema_drops_only_the_one_with_the_name_Async()
    {
        using var db = await OpenConnectionAsync();
        foreach (var name in new[] { "dropapp", "dropapp1", "drop ]'app" })
        {
            var quoted = $"[{name.Replace("]", "]]", StringComparison.Ordinal)}]";
            await db.ExecuteAsync($"CREATE SCHEMA {quoted}");
            await db.ExecuteAsync($"CREATE TABLE {quoted}.items (id int)");
        }

        // A name is not a pattern, and no character of it is left out
        Assert.False(await db.DropSchemaIfExistsAsync("dropapp?"));
        Assert.False(await db.DropSchemaIfExistsAsync("drop*"));
        Assert.False(await db.DropSchemaIfExistsAsync("drop-app"));
        Assert.Equal(3, await CountDropSchemasAsync(db));

        Assert.True(await db.DropSchemaIfExistsAsync("drop ]'app"));
        Assert.Equal(2, await CountDropSchemasAsync(db));
        Assert.True(await db.DoesTableExistAsync("dropapp", "items"));

        // The database does not distinguish case
        Assert.True(await db.DropSchemaIfExistsAsync("DropApp"));
        Assert.True(await db.DropSchemaIfExistsAsync("dropapp1"));
        Assert.Equal(0, await CountDropSchemasAsync(db));
    }

    [Fact]
    protected virtual async Task Dropping_a_schema_follows_the_case_rules_of_the_database_Async()
    {
        using var db = await OpenConnectionAsync();
        var database = db.Database;
        await db.ExecuteAsync("CREATE DATABASE dm_case_sensitive COLLATE Latin1_General_CS_AS");
        try
        {
            db.ChangeDatabase("dm_case_sensitive");
            await db.ExecuteAsync("CREATE SCHEMA DropApp");
            Assert.False(await db.DropSchemaIfExistsAsync("dropapp"));
            await db.ExecuteAsync("CREATE SCHEMA dropapp");
            Assert.True(await db.DropSchemaIfExistsAsync("DropApp"));
            Assert.Equal("dropapp", await db.ExecuteScalarAsync<string>("SELECT name FROM sys.schemas WHERE name LIKE '[dD]rop%'"));
        }
        finally
        {
            db.ChangeDatabase(database);
            await db.ExecuteAsync(
                "ALTER DATABASE dm_case_sensitive SET SINGLE_USER WITH ROLLBACK IMMEDIATE; DROP DATABASE dm_case_sensitive"
            );
        }
    }

    /// <summary>
    /// SQL Server cannot drop these. Nothing in them is dropped either, also if the application commits its transaction after the error.
    /// </summary>
    [Theory]
    [InlineData("dbo")]
    [InlineData("DBO")]
    [InlineData("guest")]
    [InlineData("sys")]
    [InlineData("information_schema")]
    protected virtual async Task A_system_schema_is_not_dropped_Async(string schemaName)
    {
        using var db = await OpenConnectionAsync();
        await db.ExecuteAsync("DROP TABLE IF EXISTS dbo.keep_me; CREATE TABLE dbo.keep_me (id int)");

        using (var tx = db.BeginTransaction())
        {
            var error = await Assert.ThrowsAsync<NotSupportedException>(() => db.DropSchemaIfExistsAsync(schemaName, tx));
            Assert.Contains(schemaName, error.Message, StringComparison.OrdinalIgnoreCase);
            tx.Commit();
        }

        await Assert.ThrowsAsync<NotSupportedException>(() => db.DropSchemaIfExistsAsync(schemaName));
        Assert.True(await db.DoesTableExistAsync("dbo", "keep_me"));
        await db.ExecuteAsync("DROP TABLE dbo.keep_me");
    }

    private static Task<int> CountDropSchemasAsync(IDbConnection db) =>
        db.ExecuteScalarAsync<int>("SELECT COUNT(*) FROM sys.schemas WHERE name LIKE 'drop%'");
}

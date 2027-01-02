using System.Data;
using Dapper;

namespace MJCZone.DapperMatic.Tests.ProviderDDLTests;

public abstract partial class PostgreSqlDatabaseMethodsTests<TDatabaseFixture>
{
    [Fact]
    protected virtual async Task A_schema_is_renamed_with_everything_in_it_Async()
    {
        using var db = await OpenConnectionAsync();
        await db.ExecuteAsync(
            """
            DROP SCHEMA IF EXISTS sn_old, sn_new, sn_taken, "Sn Other" CASCADE;
            DROP TABLE IF EXISTS public.sn_outside;
            CREATE SCHEMA sn_old;
            CREATE SCHEMA sn_taken;
            CREATE SCHEMA "Sn Other";
            CREATE TABLE sn_old.items (id int PRIMARY KEY);
            CREATE TABLE public.sn_outside (id int CONSTRAINT fk_sn_outside REFERENCES sn_old.items (id));
            CREATE VIEW sn_old.item_ids AS SELECT id FROM sn_old.items;
            INSERT INTO sn_old.items VALUES (1)
            """
        );

        Assert.False(await db.RenameSchemaIfExistsAsync("sn_old", "sn_taken"));
        await Assert.ThrowsAnyAsync<ArgumentException>(() => db.RenameSchemaIfExistsAsync("sn_old", "sn new"));
        using (var tx = db.BeginTransaction())
        {
            Assert.True(await db.RenameSchemaIfExistsAsync("sn_old", "sn_new", tx));
            tx.Rollback();
        }

        Assert.True(await db.DoesSchemaExistAsync("sn_old"));
        Assert.True(await db.RenameSchemaIfExistsAsync("SN_old", "SN_new"));
        Assert.False(await db.DoesSchemaExistAsync("sn_old"));
        Assert.True(await db.DoesTableExistAsync("sn_new", "items"));
        Assert.Equal(1, await db.ExecuteScalarAsync<int>("SELECT id FROM sn_new.item_ids"));
        var foreignKey = await db.GetForeignKeyConstraintAsync("public", "sn_outside", "fk_sn_outside");
        Assert.Equal("sn_new", foreignKey!.ReferencedSchemaName);

        // A name that DapperMatic would not give a schema
        Assert.True(await db.RenameSchemaIfExistsAsync("Sn Other", "sn_old"));
        Assert.True(await db.DoesSchemaExistAsync("sn_old"));

        await db.ExecuteAsync("DROP TABLE public.sn_outside; DROP SCHEMA sn_old, sn_new, sn_taken CASCADE");
    }

    /// <summary>
    /// PostgreSQL can have schemas whose names differ only in case. DapperMatic gives lowercase names, so that one comes first.
    /// </summary>
    [Fact]
    protected virtual async Task A_schema_can_be_renamed_to_its_own_name_in_lowercase_Async()
    {
        using var db = await OpenConnectionAsync();
        await ResetCaseSchemasAsync(db, """CREATE SCHEMA "CaseApp"; CREATE TABLE "CaseApp".items (id int)""");

        Assert.True(await db.RenameSchemaIfExistsAsync("CaseApp", "caseapp"));
        Assert.Equal(["caseapp"], await GetCaseSchemasAsync(db));
        Assert.Equal(0, await db.ExecuteScalarAsync<int>("SELECT COUNT(*) FROM caseapp.items"));

        // It has this name already
        Assert.False(await db.RenameSchemaIfExistsAsync("caseapp", "CaseApp"));

        // Another schema has it, in the same or another case
        await db.ExecuteAsync("""CREATE SCHEMA "CaseApp"; CREATE SCHEMA "CaseOther" """);
        Assert.False(await db.RenameSchemaIfExistsAsync("CaseApp", "caseapp"));
        Assert.False(await db.RenameSchemaIfExistsAsync("caseapp", "caseother"));
        Assert.Equal(["caseapp", "CaseApp", "CaseOther"], await GetCaseSchemasAsync(db));

        await ResetCaseSchemasAsync(db);
    }

    [Fact]
    protected virtual async Task Dropping_a_schema_drops_only_the_one_with_the_name_Async()
    {
        using var db = await OpenConnectionAsync();

        // One that DapperMatic did not create
        await ResetCaseSchemasAsync(db, """CREATE SCHEMA "CaseApp"; CREATE TABLE "CaseApp".items (id int)""");
        Assert.True(await db.DropSchemaIfExistsAsync("caseapp"));
        Assert.Empty(await GetCaseSchemasAsync(db));

        // The one that every other method means by this name goes first
        await ResetCaseSchemasAsync(db, """CREATE SCHEMA "CaseApp"; CREATE SCHEMA caseapp""");
        Assert.True(await db.DropSchemaIfExistsAsync("CaseApp"));
        Assert.Equal(["CaseApp"], await GetCaseSchemasAsync(db));
        Assert.True(await db.DropSchemaIfExistsAsync("CaseApp"));
        Assert.False(await db.DropSchemaIfExistsAsync("CaseApp"));

        // Neither is the one that is meant
        await ResetCaseSchemasAsync(db, """CREATE SCHEMA "CaseApp"; CREATE SCHEMA "CASEAPP" """);
        await Assert.ThrowsAsync<ArgumentException>(() => db.DropSchemaIfExistsAsync("caseapp"));
        await Assert.ThrowsAsync<ArgumentException>(() => db.RenameSchemaIfExistsAsync("caseapp", "caseother"));
        Assert.Equal(2, (await GetCaseSchemasAsync(db)).Count);
        Assert.True(await db.DropSchemaIfExistsAsync("CASEAPP"));
        Assert.Equal(["CaseApp"], await GetCaseSchemasAsync(db));

        // A name is not a pattern, and no character of it is left out
        await ResetCaseSchemasAsync(db, """CREATE SCHEMA caseapp; CREATE SCHEMA caseapp1; CREATE SCHEMA "case ""app" """);
        Assert.False(await db.DropSchemaIfExistsAsync("caseapp?"));
        Assert.False(await db.DropSchemaIfExistsAsync("case*"));
        Assert.False(await db.DropSchemaIfExistsAsync("case-app"));
        Assert.Equal(3, (await GetCaseSchemasAsync(db)).Count);
        Assert.True(await db.DropSchemaIfExistsAsync("case \"app"));
        Assert.Equal(["caseapp", "caseapp1"], await GetCaseSchemasAsync(db));

        await ResetCaseSchemasAsync(db);
    }

    private static async Task<List<string>> GetCaseSchemasAsync(IDbConnection db) =>
        (await db.QueryAsync<string>("SELECT nspname FROM pg_namespace WHERE nspname ILIKE 'case%'"))
            .OrderBy(n => n, StringComparer.OrdinalIgnoreCase)
            .ThenByDescending(n => n, StringComparer.Ordinal)
            .ToList();

    private static async Task ResetCaseSchemasAsync(IDbConnection db, string? sql = null)
    {
        foreach (var name in await GetCaseSchemasAsync(db))
        {
            await db.ExecuteAsync($"DROP SCHEMA \"{name.Replace("\"", "\"\"", StringComparison.Ordinal)}\" CASCADE");
        }

        if (sql is not null)
        {
            await db.ExecuteAsync(sql);
        }
    }
}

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
}

using System.Data.Common;
using Dapper;
using MJCZone.DapperMatic.DataAnnotations;
using MJCZone.DapperMatic.Models;

namespace MJCZone.DapperMatic.Tests.ProviderDDLTests;

public abstract partial class PostgreSqlDatabaseMethodsTests<TDatabaseFixture>
{
    private const string NoOverlap = "USING gist (room_id WITH =, during WITH &&)";

    [Fact]
    public async Task Exclusion_constraints_have_the_standard_methods_Async()
    {
        using var db = await OpenPolicyDatabaseAsync();
        await db.ExecuteAsync("CREATE EXTENSION IF NOT EXISTS btree_gist");
        await db.CreateTableIfNotExistsAsync(Bookings());
        var pg = db.PostgreSql();

        Assert.False(await pg.DoesExclusionConstraintExistAsync("rls", "bookings", "ex_room"));
        Assert.True(await pg.CreateExclusionConstraintIfNotExistsAsync("rls", "bookings", "ex_room", NoOverlap));
        Assert.False(await pg.CreateExclusionConstraintIfNotExistsAsync("rls", "bookings", "EX_Room", NoOverlap));
        Assert.True(await pg.DoesExclusionConstraintExistAsync("rls", "bookings", "ex_room"));
        await db.ExecuteAsync("INSERT INTO rls.bookings (id, room_id, during) VALUES (1, 1, '[1,5)'), (2, 1, '[5,9)'), (3, 2, '[1,9)')");
        await Assert.ThrowsAnyAsync<DbException>(() =>
            db.ExecuteAsync("INSERT INTO rls.bookings (id, room_id, during) VALUES (4, 1, '[4,6)')")
        );

        Assert.True(await pg.RenameExclusionConstraintIfExistsAsync("rls", "bookings", "ex_room", "ex_bookings_room"));
        Assert.Equal(["ex_bookings_room"], await pg.GetExclusionConstraintNamesAsync("rls", "bookings", "ex_*"));
        Assert.Empty(await pg.GetExclusionConstraintNamesAsync("rls", "bookings", "uc_*"));

        // The change is refused, because the rows break it, and the constraint stays
        var stricter = new DmPostgreSqlExclusionConstraint("ex_bookings_room", "USING gist (during WITH &&)");
        await Assert.ThrowsAnyAsync<DbException>(() => pg.AlterExclusionConstraintIfExistsAsync("rls", "bookings", stricter));
        Assert.Equal(NoOverlap, (await pg.GetExclusionConstraintAsync("rls", "bookings", "ex_bookings_room"))!.Definition);

        const string partial = "USING gist (room_id WITH =, during WITH &&) WHERE (id > 1) DEFERRABLE INITIALLY DEFERRED";
        Assert.True(await pg.AlterExclusionConstraintIfExistsAsync("rls", "bookings", new("ex_bookings_room", partial)));
        Assert.Equal(
            "USING gist (room_id WITH =, during WITH &&) WHERE ((id > 1)) DEFERRABLE INITIALLY DEFERRED",
            Assert.Single(await pg.GetExclusionConstraintsAsync("rls", "bookings")).Definition
        );
        Assert.False(await pg.AlterExclusionConstraintIfExistsAsync("rls", "bookings", new("ex_other", partial)));

        Assert.True(await pg.DropExclusionConstraintIfExistsAsync("rls", "bookings", "ex_bookings_room"));
        Assert.False(await pg.DropExclusionConstraintIfExistsAsync("rls", "bookings", "ex_bookings_room"));
        Assert.Null(await pg.GetExclusionConstraintAsync("rls", "bookings", "ex_bookings_room"));

        // The overloads for a class
        Assert.True(await pg.CreateExclusionConstraintIfNotExistsAsync<Booking>("ex_a", NoOverlap));
        Assert.True(await pg.RenameExclusionConstraintIfExistsAsync<Booking>("ex_a", "ex_b"));
        Assert.True(await pg.DoesExclusionConstraintExistAsync(typeof(Booking), "ex_b"));
        Assert.True(await pg.DropExclusionConstraintIfExistsAsync<Booking>("ex_b"));
    }

    [Fact]
    public async Task Exclusion_constraints_of_a_model_are_applied_and_read_back_Async()
    {
        using var db = await OpenPolicyDatabaseAsync();
        await db.ExecuteAsync("CREATE EXTENSION IF NOT EXISTS btree_gist");

        async Task<List<DmProviderElementChangeType>> MigrateAsync(params DmProviderElement[] elements)
        {
            var result = await PolicyMigrator(Bookings(elements)).MigrateAsync(db);
            Assert.True(result.IsComplete);

            // A second look finds nothing, although PostgreSQL stores the constraint in its own words
            var again = (await PolicyMigrator(Bookings(elements)).MigrateAsync(db, force: true)).Tables[0].Reconciliation!;
            Assert.False(again.Changed, string.Join("; ", again.ProviderElementChanges));
            Assert.Empty(again.Drift);
            return result.Tables[0].Reconciliation?.ProviderElementChanges.Select(c => c.ChangeType).ToList() ?? [];
        }

        // In other words than PostgreSQL uses itself
        await MigrateAsync(new DmPostgreSqlExclusionConstraint("ex_room", "using GIST(room_id with =, during with &&) where (id > 0 and room_id <> 7)"));
        var read = await AssertCreatesTheSameAgainAsync(db, "rls", "bookings");
        Assert.Equal(["extension btree_gist", "exclusion constraint ex_room"], read.ProviderElements.Select(e => $"{e.Kind} {e.Name}"));

        // Only the migrator changes it without being asked
        var changed = new DmPostgreSqlExclusionConstraint("ex_room", NoOverlap);
        var reported = await db.ReconcileTableAsync(Bookings(changed));
        Assert.False(reported.Changed);
        Assert.Contains("definition", Assert.Single(reported.Drift).Description, StringComparison.Ordinal);
        Assert.Equal([DmProviderElementChangeType.Changed], await MigrateAsync(changed));

        Assert.Equal(
            [DmProviderElementChangeType.Renamed],
            await MigrateAsync(new DmPostgreSqlExclusionConstraint("ex_new", NoOverlap, ["ex_room"]))
        );
        Assert.Equal(
            [DmProviderElementChangeType.Renamed, DmProviderElementChangeType.Changed],
            await MigrateAsync(new DmPostgreSqlExclusionConstraint("ex_last", "USING gist (during WITH &&)", ["ex_new"]))
        );

        var undeclared = await db.GetTableReconciliationPlanAsync(Bookings());
        Assert.Contains("ex_last", Assert.Single(undeclared.Drift).Description, StringComparison.Ordinal);
        Assert.Equal([DmProviderElementChangeType.Dropped], await MigrateAsync(new DmPostgreSqlDroppedExclusionConstraint("ex_last")));
        Assert.Empty(await db.PostgreSql().GetExclusionConstraintsAsync("rls", "bookings"));

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            MigrateAsync(changed, new DmPostgreSqlDroppedExclusionConstraint("ex_room"))
        );
    }

    [Fact]
    public async Task A_constraint_that_cannot_be_compared_is_not_replaced_Async()
    {
        using var db = await OpenPolicyDatabaseAsync();
        await db.CreateTableIfNotExistsAsync(
            Bookings(new DmPostgreSqlExclusionConstraint("ex_during", "USING gist (during WITH &&)"))
        );
        var database = await db.ExecuteScalarAsync<string>("SELECT quote_ident(current_database())");
        await db.ExecuteAsync(
            $"""
            GRANT USAGE, CREATE ON SCHEMA rls TO dm_app;
            ALTER TABLE rls.bookings OWNER TO dm_app;
            REVOKE TEMPORARY ON DATABASE {database} FROM PUBLIC;
            SET ROLE dm_app;
            """
        );
        try
        {
            var other = Bookings(new DmPostgreSqlExclusionConstraint("ex_during", "using gist (during with &&)"));
            var result = await db.ReconcileTableAsync(other, applySafeAlterations: true);
            Assert.False(result.Changed);
            Assert.Contains("could not be compared", Assert.Single(result.Drift).Description, StringComparison.Ordinal);
        }
        finally
        {
            await db.ExecuteAsync($"RESET ROLE; GRANT TEMPORARY ON DATABASE {database} TO PUBLIC");
        }
    }

    [Theory]
    [InlineData("USING gist (during WITH &&), DROP COLUMN room_id")]
    [InlineData("USING gist (during WITH &&); DROP TABLE rls.bookings")]
    [InlineData("USING gist (during WITH &&")]
    public async Task A_definition_that_is_more_than_a_definition_is_refused_Async(string definition)
    {
        using var db = await OpenPolicyDatabaseAsync();
        await db.CreateTableIfNotExistsAsync(Bookings());
        await Assert.ThrowsAsync<ArgumentException>(() =>
            db.PostgreSql().CreateExclusionConstraintIfNotExistsAsync("rls", "bookings", "ex_bad", definition)
        );
    }

    /// <summary>
    /// Row-level security without policies, and permissions, come back too.
    /// </summary>
    [Fact]
    public async Task Row_security_and_permissions_are_read_back_Async()
    {
        using var db = await OpenPolicyDatabaseAsync();
        await PolicyMigrator(
                Guide(
                    "secured",
                    new DmPostgreSqlRowSecurity(isForced: true),
                    new DmPostgreSqlGrant("dm_app", DmPostgreSqlTablePrivileges.ReadWrite),
                    new DmPostgreSqlGrant("public", DmPostgreSqlTablePrivileges.Select)
                )
            )
            .MigrateAsync(db);
        var read = await AssertCreatesTheSameAgainAsync(db, "rls", "secured");
        Assert.True(Assert.Single(read.ProviderElements.OfType<DmPostgreSqlRowSecurity>()).IsForced);
        Assert.Equal(2, read.ProviderElements.OfType<DmPostgreSqlGrant>().Count());

        // The other methods that read tables give the same
        var all = await db.GetTablesAsync("rls");
        Assert.Equal(
            read.ProviderElements.Select(e => e.ToString()),
            all.Single(t => t.TableName == "secured").ProviderElements.Select(e => e.ToString())
        );
        Assert.Empty((await db.GetTableAsync("rls", "dm_table_state") ?? all[0]).ProviderElements.OfType<DmPostgreSqlPolicy>());
    }

    private static DmTable Bookings(params DmProviderElement[] elements) =>
        new(
            "rls",
            "bookings",
            [
                new DmColumn("rls", "bookings", "id", typeof(int), isPrimaryKey: true),
                new DmColumn("rls", "bookings", "room_id", typeof(int)),
                new DmColumn("rls", "bookings", "during", typeof(string), new() { [DbProviderType.PostgreSql] = "int4range" }),
            ]
        )
        {
            ProviderElements = [.. elements],
        };

    [DmTable("rls", "bookings")]
    private sealed class Booking;
}

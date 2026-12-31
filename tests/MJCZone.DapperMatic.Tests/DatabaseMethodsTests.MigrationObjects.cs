using Dapper;
using MJCZone.DapperMatic.DataAnnotations;
using MJCZone.DapperMatic.Migrations;
using MJCZone.DapperMatic.Models;

namespace MJCZone.DapperMatic.Tests;

public abstract partial class DatabaseMethodsTests
{
    [Fact]
    protected virtual async Task The_migrator_manages_registered_views_functions_and_sequences_Async()
    {
        using var db = await OpenConnectionAsync();
        var provider = db.GetDbProviderType();
        var hasSequences = await db.SupportsSequencesAsync();
        await ResetObjectsAsync(db);
        var events = new List<DmMigrationEvent>();
        DmMigrator Migrator() => new(new DmMigrationOptions { TableStateTableName = "ob_ledger", Log = events.Add });
        DmTable Users(int length, bool hasLegacy) =>
            new(
                null,
                "ob_users",
                [
                    new DmColumn(null, "ob_users", "id", typeof(int), isPrimaryKey: true),
                    new DmColumn(null, "ob_users", "email", typeof(string), length: length),
                    .. hasLegacy ? new[] { new DmColumn(null, "ob_users", "legacy", typeof(int), isNullable: true) } : [],
                ]
            )
            {
                DroppedColumns = hasLegacy ? [] : ["legacy"],
            };
        DmMigrator First() =>
            Migrator()
                // The views are registered in the wrong order on purpose
                .AddView<ObEmails>()
                .AddView(new DmView(null, "ob_active", "SELECT id, email, legacy FROM ob_users"))
                .AddSequence<ObNumbers>()
                .AddFunction<ObTwice>()
                .AddTable(Users(50, hasLegacy: true));

        // Everything is created, and the next run only reads the ledger
        var plan = await First().GetPlanAsync(db);
        Assert.True(plan.HasChanges);
        Assert.Equal(provider == DbProviderType.Sqlite ? 3 : 4, plan.Objects.Count);
        var result = await First().MigrateAsync(db);
        Assert.True(result.IsComplete, string.Join("; ", result.Objects));
        Assert.All(
            result.Objects,
            o => Assert.Equal(o.State.Kind == "sequence" && !hasSequences ? DmObjectMigrationOutcome.NotSupported : DmObjectMigrationOutcome.Created, o.Outcome)
        );
        await db.ExecuteAsync("INSERT INTO ob_users (id, email) VALUES (1, 'a')");
        Assert.Equal("a", await db.ExecuteScalarAsync<string>("SELECT email FROM ob_emails"));
        Assert.Equal(hasSequences, await db.DoesSequenceExistAsync(null, "ob_numbers"));
        result = await First().MigrateAsync(db);
        Assert.False(result.LockTaken);
        Assert.All(result.Objects, o => Assert.Equal(DmObjectMigrationOutcome.Unchanged, o.Outcome));
        Assert.False((await First().GetPlanAsync(db)).HasChanges);

        // The table loses a column that a view used, and another one gets longer. Views do not stop that.
        DmMigrator Second() =>
            Migrator()
                .AddView<ObEmails>()
                .AddView(new DmView(null, "ob_active", "SELECT id, email FROM ob_users WHERE id > 0"))
                .AddSequence(new DmSequence(null, "ob_numbers", incrementBy: 5))
                .AddTable(Users(100, hasLegacy: false));
        result = await Second().MigrateAsync(db);
        Assert.True(result.IsComplete, string.Join("; ", result.Objects.Select(o => o.ToString()).Concat(result.Tables.SelectMany(t => t.Reconciliation!.Blocked.Select(b => b.ToString())))));
        var outcomes = result.Objects.ToDictionary(o => o.State.ObjectKey[(o.State.ObjectKey.LastIndexOf('.') + 1)..].Split(':')[^1], o => o.Outcome);
        Assert.Equal(DmObjectMigrationOutcome.Updated, outcomes["ob_active"]);
        Assert.Equal(
            provider == DbProviderType.PostgreSql ? DmObjectMigrationOutcome.Recreated : DmObjectMigrationOutcome.Unchanged,
            outcomes["ob_emails"]
        );
        Assert.Equal("a", await db.ExecuteScalarAsync<string>("SELECT email FROM ob_emails"));
        Assert.False(await db.DoesColumnExistAsync(null, "ob_users", "legacy"));

        // An older version of the application does not bring the old view back
        result = await First().MigrateAsync(db);
        Assert.Contains(result.Objects, o => o is { Outcome: DmObjectMigrationOutcome.Superseded, State.Kind: "view" });
        Assert.DoesNotContain("legacy", (await db.GetViewAsync(null, "ob_active"))!.Definition);
        Assert.Contains(events, e => e.Kind == DmMigrationEventKind.ObjectSuperseded);

        // A view that the database refuses is tried again, and the old one stays
        if (provider != DbProviderType.Sqlite)
        {
            DmMigrator Wrong(string definition) => Migrator().AddView(new DmView(null, "ob_active", definition));
            result = await Wrong("SELECT nothing FROM ob_users").MigrateAsync(db);
            Assert.False(result.IsComplete);
            Assert.NotNull(result.Objects.Single().Blocked);
            Assert.Equal(1, await db.ExecuteScalarAsync<int>("SELECT COUNT(*) FROM ob_active"));
            Assert.True((await Wrong("SELECT id, email AS mail FROM ob_users").GetPlanAsync(db)).HasChanges);
            var throwing = new DmMigrator(new DmMigrationOptions { TableStateTableName = "ob_ledger", ThrowOnBlocked = true });
            await Assert.ThrowsAsync<DmMigrationException>(
                () => throwing.AddView(new DmView(null, "ob_active", "SELECT nothing FROM ob_users")).MigrateAsync(db)
            );
        }

        // Drops happen once
        DmMigrator Drops() => Migrator().DropView("ob_active").DropView("ob_emails").DropFunction("ob_twice").DropSequence("ob_numbers");
        Assert.Equal(4, (await Drops().GetPlanAsync(db)).ObjectsToDrop.Count);
        result = await Drops().MigrateAsync(db);
        Assert.True(result.IsComplete, string.Join("; ", result.ObjectDrops));
        Assert.False(await db.DoesViewExistAsync(null, "ob_active"));
        Assert.False(await db.DoesSequenceExistAsync(null, "ob_numbers"));
        Assert.True(await db.CreateViewIfNotExistsAsync(null, "ob_active", "SELECT id FROM ob_users"));
        Assert.Empty((await Drops().MigrateAsync(db, force: true)).ObjectDrops);
        Assert.True(await db.DoesViewExistAsync(null, "ob_active"));
        await Assert.ThrowsAsync<InvalidOperationException>(() => Second().DropView("ob_active").MigrateAsync(db));
        Assert.Throws<ArgumentException>(() => Migrator().AddView<ObEmails>().AddView(typeof(ObEmails)));
        await ResetObjectsAsync(db);
    }

    private static async Task ResetObjectsAsync(System.Data.IDbConnection db)
    {
        await db.DropViewIfExistsAsync(null, "ob_emails");
        await db.DropViewIfExistsAsync(null, "ob_active");
        await db.DropTableIfExistsAsync(null, "ob_users");
        await db.DropTableIfExistsAsync(null, "ob_ledger");
        if (await db.SupportsSequencesAsync())
        {
            await db.DropSequenceIfExistsAsync(null, "ob_numbers");
        }
    }

    [DmView("SELECT email FROM ob_active", viewName: "ob_emails")]
    public class ObEmails { }

    [DmSequence(sequenceName: "ob_numbers")]
    public class ObNumbers { }

    [DmPostgreSqlFunction("ob_twice", "integer", "SELECT n * 2", parameters: "n integer")]
    [DmSqlServerFunction("ob_twice", "int", "RETURN @n * 2", parameters: "@n int")]
    [DmMySqlFunction("ob_twice", "int", "RETURN n * 2", parameters: "n int", isDeterministic: true)]
    public class ObTwice { }

    /// <summary>
    /// An application that is still on an older version declares the drop too, when a newer one has created the thing again.
    /// </summary>
    [Fact]
    protected virtual async Task An_older_version_does_not_drop_again_what_a_newer_one_created_again_Async()
    {
        using var db = await OpenConnectionAsync();
        await ResetObjectsAsync(db);
        foreach (var name in new[] { "ob_again", "ob_users", "ob_ledger" })
        {
            await db.DropTableIfExistsAsync(null, name);
        }

        DmMigrator Migrator() => new(new DmMigrationOptions { TableStateTableName = "ob_ledger" });
        DmTable Table(string column) => new(null, "ob_again", [new DmColumn(null, "ob_again", column, typeof(int), isPrimaryKey: true)]);
        DmMigrator Older() => Migrator().DropView("ob_old_view").DropTable("ob_again");
        DmMigrator Newer() => Migrator().AddTable(Table("b")).AddView(new DmView(null, "ob_old_view", "SELECT b FROM ob_again"));

        await db.CreateTableIfNotExistsAsync(Table("a"));
        await db.CreateViewIfNotExistsAsync(null, "ob_old_view", "SELECT a FROM ob_again");
        var result = await Older().MigrateAsync(db);
        Assert.True(result.ObjectDrops[0].Dropped && result.TableDrops[0].Dropped);
        Assert.True((await Newer().MigrateAsync(db)).IsComplete);

        Assert.False((await Older().GetPlanAsync(db)).HasChanges);
        await Older().MigrateAsync(db);
        Assert.True(await db.DoesTableExistAsync(null, "ob_again"));
        Assert.True(await db.DoesViewExistAsync(null, "ob_old_view"));
        result = await Newer().MigrateAsync(db);
        Assert.Equal(DmObjectMigrationOutcome.Unchanged, result.Objects[0].Outcome);

        // A sequence cannot be renamed and dropped
        await Assert.ThrowsAsync<InvalidOperationException>(
            () => Migrator().DropSequence("ob_a").AddSequence(new DmSequence(null, "ob_b", previousNames: ["ob_a"])).MigrateAsync(db)
        );
        await db.DropViewIfExistsAsync(null, "ob_old_view");
        await db.DropTableIfExistsAsync(null, "ob_again");
        await db.DropTableIfExistsAsync(null, "ob_ledger");
    }
}

using System.Data.Common;
using Dapper;
using MJCZone.DapperMatic.DataAnnotations;
using MJCZone.DapperMatic.Models;

namespace MJCZone.DapperMatic.Tests;

public abstract partial class DatabaseMethodsTests
{
    [Theory]
    [InlineData(null)]
    [InlineData("my_app")]
    protected virtual async Task Sequences_can_be_created_read_changed_renamed_and_dropped_Async(string? schemaName)
    {
        using var db = await OpenConnectionAsync();
        await InitFreshSchemaAsync(db, schemaName);
        var sequence = new DmSequence(
            schemaName,
            "invoice_numbers",
            startValue: 100,
            incrementBy: 5,
            minValue: 10,
            maxValue: 1000,
            isCycling: true,
            cacheSize: 20,
            dotnetType: typeof(int)
        );

        if (!await db.SupportsSequencesAsync())
        {
            Assert.False(await db.DoesSequenceExistAsync(schemaName, "invoice_numbers"));
            Assert.Empty(await db.GetSequencesAsync(schemaName));
            Assert.False(await db.DropSequenceIfExistsAsync(schemaName, "invoice_numbers"));
            await Assert.ThrowsAsync<NotSupportedException>(() => db.CreateSequenceIfNotExistsAsync(sequence));
            return;
        }

        foreach (var name in await db.GetSequenceNamesAsync(schemaName))
        {
            await db.DropSequenceIfExistsAsync(schemaName, name);
        }

        Assert.True(await db.CreateSequenceIfNotExistsAsync(sequence));
        Assert.False(await db.CreateSequenceIfNotExistsAsync(sequence));
        Assert.True(await db.DoesSequenceExistAsync(schemaName, "invoice_numbers"));
        Assert.Equal((100L, 105L), (await NextAsync("invoice_numbers"), await NextAsync("invoice_numbers")));

        var stored = await db.GetSequenceAsync(schemaName, "invoice_numbers");
        Assert.NotNull(stored);
        Assert.Equal((100, 5, 10, 1000, true, 20), Facets(stored));

        // It goes on from the number that it has reached
        Assert.True(
            await db.AlterSequenceIfExistsAsync(
                new DmSequence(schemaName, "invoice_numbers", startValue: 7, incrementBy: 1, dotnetType: typeof(int))
            )
        );
        stored = await db.GetSequenceAsync(schemaName, "invoice_numbers");
        Assert.Equal((1, null, false), (stored!.IncrementBy, stored.MinValue, stored.IsCycling));
        Assert.True(await NextAsync("invoice_numbers") > 105);

        Assert.True(await db.RenameSequenceIfExistsAsync(schemaName, "invoice_numbers", "document_numbers"));
        Assert.False(await db.RenameSequenceIfExistsAsync(schemaName, "invoice_numbers", "document_numbers"));
        Assert.True(await NextAsync("document_numbers") > 106);

        // Without options, it is the same in every database. Counting down too.
        Assert.True(await db.CreateSequenceIfNotExistsAsync(schemaName, "plain_numbers"));
        Assert.True(await db.CreateSequenceIfNotExistsAsync(schemaName, "down_numbers", incrementBy: -1));
        Assert.Equal((1L, 2L), (await NextAsync("plain_numbers"), await NextAsync("plain_numbers")));
        Assert.Equal((-1L, -2L), (await NextAsync("down_numbers"), await NextAsync("down_numbers")));
        Assert.Equal((null, 1, null, null, false, null), Facets((await db.GetSequenceAsync(schemaName, "plain_numbers"))!));
        Assert.Equal((null, -1, null, null, false, null), Facets((await db.GetSequenceAsync(schemaName, "down_numbers"))!));

        Assert.Equal(
            ["document_numbers", "down_numbers", "plain_numbers"],
            (await db.GetSequenceNamesAsync(schemaName)).Select(n => n.ToLowerInvariant())
        );
        Assert.Equal(["plain_numbers"], await db.GetSequenceNamesAsync(schemaName, "plain*"));
        Assert.DoesNotContain("plain_numbers", await db.GetTableNamesAsync(schemaName), StringComparer.OrdinalIgnoreCase);

        foreach (var name in await db.GetSequenceNamesAsync(schemaName))
        {
            Assert.True(await db.DropSequenceIfExistsAsync(schemaName, name));
        }

        Assert.False(await db.DropSequenceIfExistsAsync(schemaName, "plain_numbers"));

        static (long?, long, long?, long?, bool, int?) Facets(DmSequence s) =>
            (s.StartValue, s.IncrementBy, s.MinValue, s.MaxValue, s.IsCycling, s.CacheSize);

        Task<long> NextAsync(string name) => NextNumberAsync(db, schemaName, name);
    }

    [Fact]
    protected virtual async Task A_sequence_that_a_default_uses_stays_Async()
    {
        using var db = await OpenConnectionAsync();
        await InitFreshSchemaAsync(db, null);
        if (!await db.SupportsSequencesAsync())
        {
            return;
        }

        await db.CreateSequenceIfNotExistsAsync<TicketNumbers>();
        await db.CreateTableIfNotExistsAsync(
            null,
            "seq_tickets",
            [
                new DmColumn(
                    "number",
                    typeof(long),
                    defaultExpression: db.GetDbProviderType() switch
                    {
                        DbProviderType.SqlServer => "NEXT VALUE FOR dbo.ticket_numbers",
                        _ => "nextval(" + (db.GetDbProviderType() == DbProviderType.PostgreSql ? "'ticket_numbers'" : "ticket_numbers") + ")",
                    }
                ),
                new DmColumn("title", typeof(string), length: 50),
            ]
        );
        var table = db.GetSchemaQualifiedTableName(null, "seq_tickets");
        await db.ExecuteAsync($"INSERT INTO {table} (title) VALUES ('a')");
        await db.ExecuteAsync($"INSERT INTO {table} (title) VALUES ('b')");
        Assert.Equal([1000L, 1001L], await db.QueryAsync<long>($"SELECT number FROM {table} ORDER BY number"));

        await Assert.ThrowsAnyAsync<DbException>(() => db.DropSequenceIfExistsAsync<TicketNumbers>());
        Assert.True(await db.DoesSequenceExistAsync<TicketNumbers>());

        // The table read from the database uses the sequence too
        var read = await db.GetTableAsync(null, "seq_tickets");
        await db.DropTableIfExistsAsync(null, "seq_tickets");
        await db.CreateTableIfNotExistsAsync(read!);
        await db.ExecuteAsync($"INSERT INTO {table} (title) VALUES ('c')");
        Assert.Equal(1002L, await db.ExecuteScalarAsync<long>($"SELECT number FROM {table}"));

        await db.DropTableIfExistsAsync(null, "seq_tickets");
        Assert.True(await db.DropSequenceIfExistsAsync<TicketNumbers>());
    }

    [Fact]
    protected virtual async Task A_sequence_that_cannot_work_is_refused_Async()
    {
        using var db = await OpenConnectionAsync();
        await Assert.ThrowsAsync<ArgumentException>(() => db.CreateSequenceIfNotExistsAsync(null, "s", incrementBy: 0));
        await Assert.ThrowsAsync<ArgumentException>(() => db.CreateSequenceIfNotExistsAsync(null, "s", startValue: 0));
        await Assert.ThrowsAsync<ArgumentException>(() => db.CreateSequenceIfNotExistsAsync(null, "s", minValue: 5, maxValue: 4));
        await Assert.ThrowsAsync<ArgumentException>(() => db.CreateSequenceIfNotExistsAsync(null, "my sequence"));
    }

    /// <summary>
    /// Takes the next number of a sequence.
    /// </summary>
    protected static Task<long> NextNumberAsync(System.Data.IDbConnection db, string? schemaName, string sequenceName)
    {
        var name = db.GetSchemaQualifiedTableName(schemaName, sequenceName);
        return db.ExecuteScalarAsync<long>(
            db.GetDbProviderType() == DbProviderType.PostgreSql ? $"SELECT nextval('{name}')" : $"SELECT NEXT VALUE FOR {name}"
        );
    }

    [DmSequence(sequenceName: "ticket_numbers", startValue: 1000, cacheSize: 0)]
    public class TicketNumbers { }

    [Fact]
    protected virtual async Task The_limits_of_a_sequence_can_move_past_its_start_Async()
    {
        using var db = await OpenConnectionAsync();
        if (!await db.SupportsSequencesAsync())
        {
            return;
        }

        await db.DropSequenceIfExistsAsync(null, "sq_moved");
        if (db.GetDbProviderType() == DbProviderType.SqlServer)
        {
            // SQL Server only changes the start of a sequence by starting it again, so it refuses such limits
            var wide = new DmSequence(null, "sq_moved", dotnetType: typeof(decimal));
            Assert.True(await db.CreateSequenceIfNotExistsAsync(wide));
            Assert.Null((await db.GetSequenceAsync(null, "sq_moved"))!.MaxValue);
            await db.DropSequenceIfExistsAsync(null, "sq_moved");
            return;
        }

        await db.CreateSequenceIfNotExistsAsync(new DmSequence(null, "sq_moved", cacheSize: 1000));
        Assert.True(await db.AlterSequenceIfExistsAsync(new DmSequence(null, "sq_moved", incrementBy: 5000, cacheSize: 1000)));
        var next = db.GetDbProviderType() == DbProviderType.MySql ? "SELECT NEXTVAL(sq_moved)" : "SELECT nextval('sq_moved')";
        await db.ExecuteScalarAsync<long>(next);
        var last = await db.ExecuteScalarAsync<long>(next);

        // The new start is above the old one, and the sequence goes on from where it was. A change skips the numbers in the cache.
        var moved = new DmSequence(null, "sq_moved", startValue: 2000, incrementBy: 5000, minValue: 1000, cacheSize: 1000);
        Assert.True(await db.AlterSequenceIfExistsAsync(moved));
        var following = await db.ExecuteScalarAsync<long>(next);
        Assert.True(following > last && (following - last) % 5000 == 0, $"{following} after {last}");
        var stored = (await db.GetSequenceAsync(null, "sq_moved"))!;
        Assert.Equal((1000L, 2000L), (stored.MinValue ?? 1, stored.StartValue));
        await db.DropSequenceIfExistsAsync(null, "sq_moved");
    }
}

using Dapper;
using MJCZone.DapperMatic.Models;

namespace MJCZone.DapperMatic.Tests;

public abstract partial class DatabaseMethodsTests
{
    [Fact]
    protected virtual async Task Names_with_unsupported_characters_are_refused_Async()
    {
        using var db = await OpenConnectionAsync();
        await db.DropTableIfExistsAsync(null, "names_t");
        await db.CreateTableIfNotExistsAsync(
            null,
            "names_t",
            [new DmColumn("id", typeof(int), isNullable: false), new DmColumn("code", typeof(int), isNullable: true)]
        );

        async Task Refuses(string name, Func<Task> change)
        {
            var error = await Assert.ThrowsAsync<ArgumentException>(change);
            Assert.Contains($"'{name}'", error.Message, StringComparison.Ordinal);
        }

        // Everything that is created
        await Refuses("order-items", () => db.CreateTableIfNotExistsAsync(null, "order-items", [new DmColumn("id", typeof(int))]));
        await Refuses("size (cm)", () => db.CreateTableIfNotExistsAsync(null, "names_u", [new DmColumn("size (cm)", typeof(int))]));
        await Refuses("größe", () => db.CreateColumnIfNotExistsAsync(null, "names_t", "größe", typeof(int), isNullable: true));
        await Refuses("ix-code", () => db.CreateIndexIfNotExistsAsync(null, "names_t", "ix-code", [new("code")]));
        await Refuses("the code", () => db.CreateIndexIfNotExistsAsync(null, "names_t", "ix_code", [new("the code")]));
        await Refuses("uc-code", () => db.CreateUniqueConstraintIfNotExistsAsync(null, "names_t", "uc-code", [new("code")]));
        await Refuses("pk-id", () => db.CreatePrimaryKeyConstraintIfNotExistsAsync(null, "names_t", "pk-id", [new("id")]));
        await Refuses("df-code", () => db.CreateDefaultConstraintIfNotExistsAsync(null, "names_t", "code", "df-code", "1"));
        await Refuses(
            "fk-code",
            () => db.CreateForeignKeyConstraintIfNotExistsAsync(null, "names_t", "fk-code", [new("code")], "names_t", [new("id")])
        );
        await Refuses("names-v", () => db.CreateViewIfNotExistsAsync(null, "names-v", "SELECT 1 AS a"));
        if (await db.SupportsCheckConstraintsAsync())
        {
            await Refuses("ck-code", () => db.CreateCheckConstraintIfNotExistsAsync(null, "names_t", null, "ck-code", "code > 0"));
        }

        // Every new name
        await Refuses("names-t", () => db.RenameTableIfExistsAsync(null, "names_t", "names-t"));
        await Refuses("the code", () => db.RenameColumnIfExistsAsync(null, "names_t", "code", "the code"));
        await Refuses("ix-new", () => db.RenameIndexIfExistsAsync(null, "names_t", "ix_code", "ix-new"));

        // A plan says so before anything changes
        var model = new DmTable(null, "names_t", [new DmColumn("id", typeof(int)), new DmColumn("new", typeof(int), isNullable: true), new DmColumn("the code", typeof(int), isNullable: true)]);
        await Refuses("the code", () => db.GetTableReconciliationPlanAsync(model));
        await Refuses("the code", () => db.ReconcileTableAsync(model));
        var table = await db.GetTableAsync(null, "names_t");
        Assert.Equal(["id", "code"], table!.Columns.Select(c => c.ColumnName));

        await db.DropTableIfExistsAsync(null, "names_t");
    }

    [Fact]
    protected virtual async Task A_model_can_describe_a_table_that_has_unsupported_names_Async()
    {
        using var db = await OpenConnectionAsync();
        await db.DropTableIfExistsAsync(null, "names_old");
        await db.CreateTableIfNotExistsAsync(null, "names_old", [new DmColumn("id", typeof(int), isNullable: false)]);
        var quote = db.GetQuotedIdentifier("x");
        await db.ExecuteAsync(
            $"ALTER TABLE {db.GetQuotedIdentifier("names_old")} ADD {quote[0]}Order Date{quote[^1]} int NULL"
        );

        var model = new DmTable(
            null,
            "names_old",
            [
                new DmColumn("id", typeof(int), isNullable: false),
                new DmColumn("Order Date", typeof(int), isNullable: true),
                new DmColumn("added", typeof(int), isNullable: true),
            ]
        );
        Assert.False(await db.CreateTableIfNotExistsAsync(model));
        var result = await db.ReconcileTableAsync(model);
        Assert.Equal("added", Assert.Single(result.Applied).Name);
        var table = await db.GetTableAsync(null, "names_old");
        Assert.Equal(["id", "Order Date", "added"], table!.Columns.Select(c => c.ColumnName));

        await db.DropTableIfExistsAsync(null, "names_old");
    }

    /// <summary>
    /// An empty new name is a mistake, as a name with an unsupported character is, also for something that does not exist.
    /// </summary>
    [Fact]
    protected virtual async Task Renaming_to_an_empty_name_is_refused_Async()
    {
        using var db = await OpenConnectionAsync();
        await db.DropViewIfExistsAsync(null, "names_ev");
        await db.DropTableIfExistsAsync(null, "names_e");
        await db.CreateTableIfNotExistsAsync(
            null,
            "names_e",
            [new DmColumn("id", typeof(int), isNullable: false), new DmColumn("code", typeof(int), isNullable: true)]
        );
        await db.CreateIndexIfNotExistsAsync(null, "names_e", "ix_names_e", [new("code")]);
        await db.CreateViewIfNotExistsAsync(null, "names_ev", "SELECT 1 AS a");

        foreach (var name in new[] { string.Empty, " " })
        {
            Task Refuses(Func<Task> change) => Assert.ThrowsAnyAsync<ArgumentException>(change);

            await Refuses(() => db.RenameTableIfExistsAsync(null, "names_e", name));
            await Refuses(() => db.RenameColumnIfExistsAsync(null, "names_e", "code", name));
            await Refuses(() => db.RenameIndexIfExistsAsync(null, "names_e", "ix_names_e", name));
            await Refuses(() => db.RenameViewIfExistsAsync(null, "names_ev", name));
            await Refuses(() => db.RenamePrimaryKeyConstraintIfExistsAsync(null, "names_e", name));

            await Refuses(() => db.RenameColumnIfExistsAsync(null, "names_e", "missing", name));
            await Refuses(() => db.RenameIndexIfExistsAsync(null, "names_e", "missing", name));
            await Refuses(() => db.RenameUniqueConstraintIfExistsAsync(null, "names_e", "missing", name));
            await Refuses(() => db.RenameCheckConstraintIfExistsAsync(null, "names_e", "missing", name));
            await Refuses(() => db.RenameForeignKeyConstraintIfExistsAsync(null, "names_e", "missing", name));
            await Refuses(() => db.RenameViewIfExistsAsync(null, "missing", name));
        }

        var table = await db.GetTableAsync(null, "names_e");
        Assert.Equal(["id", "code"], table!.Columns.Select(c => c.ColumnName));
        Assert.Equal("ix_names_e", Assert.Single(table.Indexes).IndexName);
        Assert.True(await db.DoesViewExistAsync(null, "names_ev"));

        await db.DropViewIfExistsAsync(null, "names_ev");
        await db.DropTableIfExistsAsync(null, "names_e");
    }
}

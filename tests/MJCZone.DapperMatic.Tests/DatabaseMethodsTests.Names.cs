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

    /// <summary>
    /// Issue #43: characters were removed from a name, so that a method found, changed or dropped something else.
    /// </summary>
    [Fact]
    protected virtual async Task A_name_means_only_what_has_exactly_that_name_Async()
    {
        using var db = await OpenConnectionAsync();
        var closeQuote = db.GetQuotedIdentifier("x")[^1];

        // Each pair was the same name for DapperMatic
        foreach (var (other, plain) in new[] { ("names-x", "namesx"), ("names x", "namesx"), ("_namesx", "namesx"), ($"names{closeQuote}'x", "namesx") })
        {
            await DropAllAsync(other, plain);

            // Only the plain one exists
            await db.ExecuteAsync($"CREATE TABLE {db.GetQuotedIdentifier(plain)} (id int NOT NULL, orderdate int NULL)");
            Assert.False(await db.DoesTableExistAsync(null, other));
            Assert.Null(await db.GetTableAsync(null, other));
            Assert.Empty(await db.GetTableNamesAsync(null, other));
            Assert.Empty(await db.GetTablesAsync(null, other));
            Assert.False(await db.DropTableIfExistsAsync(null, other));
            Assert.False(await db.TruncateTableIfExistsAsync(null, other));
            Assert.False(await db.RenameTableIfExistsAsync(null, other, "names_new"));
            Assert.True(await db.DoesTableExistAsync(null, plain));

            // Both exist
            await db.ExecuteAsync(
                $"CREATE TABLE {db.GetQuotedIdentifier(other)} (id int NOT NULL, {db.GetQuotedIdentifier("order date")} int NULL, orderdate int NULL)"
            );
            await db.ExecuteAsync($"INSERT INTO {db.GetQuotedIdentifier(plain)} (id) VALUES (1)");
            await db.ExecuteAsync($"INSERT INTO {db.GetQuotedIdentifier(other)} (id) VALUES (1)");
            Assert.True(await db.DoesTableExistAsync(null, other));
            Assert.Equal(other, (await db.GetTableAsync(null, other))!.TableName);
            Assert.Equal(other, Assert.Single(await db.GetTableNamesAsync(null, other)));
            Assert.Equal(other, Assert.Single(await db.GetTablesAsync(null, other)).TableName);
            Assert.Equal(plain, (await db.GetTableAsync(null, plain))!.TableName);

            Assert.True(await db.TruncateTableIfExistsAsync(null, other));
            Assert.Equal(0, await CountAsync(other));
            Assert.Equal(1, await CountAsync(plain));

            Assert.True(await db.DoesColumnExistAsync(null, other, "order date"));
            Assert.Equal("order date", (await db.GetColumnAsync(null, other, "order date"))!.ColumnName);
            Assert.False(await db.DoesColumnExistAsync(null, plain, "order date"));
            Assert.False(await db.DropColumnIfExistsAsync(null, plain, "order date"));
            Assert.True(await db.RenameColumnIfExistsAsync(null, other, "order date", "renamed"));
            Assert.True(await db.DoesColumnExistAsync(null, other, "renamed"));
            await db.ExecuteAsync($"ALTER TABLE {db.GetQuotedIdentifier(other)} ADD {db.GetQuotedIdentifier("order date")} int NULL");
            Assert.True(await db.DropColumnIfExistsAsync(null, other, "order date"));
            Assert.True(await db.DropColumnIfExistsAsync(null, other, "renamed"));
            Assert.Equal(["id", "orderdate"], (await db.GetTableAsync(null, other))!.Columns.Select(c => c.ColumnName));

            Assert.True(await db.DropTableIfExistsAsync(null, other));
            Assert.False(await db.DoesTableExistAsync(null, other));
            Assert.Equal(1, await CountAsync(plain));

            // A table with such a name can get another one
            await db.ExecuteAsync($"CREATE TABLE {db.GetQuotedIdentifier(other)} (id int NOT NULL)");
            Assert.True(await db.RenameTableIfExistsAsync(null, other, "names_new"));
            Assert.True(await db.DoesTableExistAsync(null, plain));
            Assert.False(await db.DoesTableExistAsync(null, other));
            await DropAllAsync(other, plain, "names_new");
        }

        async Task<int> CountAsync(string name) =>
            await db.ExecuteScalarAsync<int>($"SELECT COUNT(*) FROM {db.GetQuotedIdentifier(name)}");

        async Task DropAllAsync(params string[] names)
        {
            foreach (var name in names)
            {
                await db.DropTableIfExistsAsync(null, name);
            }
        }
    }

    [Fact]
    protected virtual async Task Parts_of_a_table_and_views_are_found_only_by_their_exact_name_Async()
    {
        using var db = await OpenConnectionAsync();
        string Quote(string name) => db.GetQuotedIdentifier(name);
        await db.DropViewIfExistsAsync(null, "names-v");
        await db.DropViewIfExistsAsync(null, "names_v");
        await db.DropViewIfExistsAsync(null, "namesv");
        await db.DropTableIfExistsAsync(null, "names_p");
        await db.ExecuteAsync(
            $"CREATE TABLE names_p (id int NOT NULL, a int NULL, b int NULL, CONSTRAINT {Quote("uc-a")} UNIQUE (a), CONSTRAINT uca UNIQUE (b))"
        );
        await db.ExecuteAsync($"CREATE INDEX {Quote("ix-a")} ON names_p (a, id)");
        await db.ExecuteAsync("CREATE INDEX ixa ON names_p (b, id)");
        await db.ExecuteAsync($"CREATE VIEW {Quote("names-v")} AS SELECT 1 AS a");
        await db.ExecuteAsync("CREATE VIEW namesv AS SELECT 2 AS a");

        Assert.Equal("ix-a", (await db.GetIndexAsync(null, "names_p", "ix-a"))!.IndexName);
        Assert.False(await db.DoesIndexExistAsync(null, "names_p", "ix a"));
        Assert.False(await db.DropIndexIfExistsAsync(null, "names_p", "ix a"));
        Assert.True(await db.RenameIndexIfExistsAsync(null, "names_p", "ix-a", "ix_a"));
        Assert.True(await db.DropIndexIfExistsAsync(null, "names_p", "ix_a"));
        Assert.True(await db.DoesIndexExistAsync(null, "names_p", "ixa"));

        Assert.Equal("uc-a", (await db.GetUniqueConstraintAsync(null, "names_p", "uc-a"))!.ConstraintName);
        Assert.False(await db.DropUniqueConstraintIfExistsAsync(null, "names_p", "uc a"));
        Assert.True(await db.DropUniqueConstraintIfExistsAsync(null, "names_p", "uc-a"));
        Assert.True(await db.DoesUniqueConstraintExistAsync(null, "names_p", "uca"));

        Assert.Equal("names-v", (await db.GetViewAsync(null, "names-v"))!.ViewName);
        Assert.False(await db.DropViewIfExistsAsync(null, "names v"));
        Assert.True(await db.RenameViewIfExistsAsync(null, "names-v", "names_v"));
        Assert.True(await db.DropViewIfExistsAsync(null, "names_v"));
        Assert.True(await db.DoesViewExistAsync(null, "namesv"));

        // A name is not a pattern, and a filter with nothing but other characters does not mean everything
        Assert.False(await db.DoesIndexExistAsync(null, "names_p", "ix*"));
        Assert.False(await db.DoesUniqueConstraintExistAsync(null, "names_p", "uc?"));
        Assert.False(await db.DoesColumnExistAsync(null, "names_p", "*"));
        Assert.False(await db.DropViewIfExistsAsync(null, "names*"));
        Assert.False(await db.DoesViewExistAsync(null, "é"));
        Assert.Empty(await db.GetViewNamesAsync(null, "%"));
        Assert.Contains("namesv", await db.GetViewNamesAsync(null, "names?"));

        await db.DropViewIfExistsAsync(null, "namesv");
        await db.DropTableIfExistsAsync(null, "names_p");
    }

    [Fact]
    protected virtual async Task Underscores_at_the_ends_of_names_stay_Async()
    {
        using var db = await OpenConnectionAsync();
        await db.DropTableIfExistsAsync(null, "_names_u_");
        await db.DropTableIfExistsAsync(null, "names_u");
        var model = new DmTable(
            null,
            "_names_u_",
            [
                new DmColumn("_id", typeof(int), isNullable: false, isPrimaryKey: true),
                new DmColumn("v_", typeof(int), isNullable: false, isUnique: true),
                new DmColumn("__w", typeof(int), isNullable: true, isIndexed: true),
            ]
        );

        Assert.True(await db.CreateTableIfNotExistsAsync(model));
        Assert.True(await db.DoesTableExistAsync(null, "_names_u_"));
        Assert.False(await db.DoesTableExistAsync(null, "names_u"));
        Assert.False(await db.CreateTableIfNotExistsAsync(model));
        var table = await db.GetTableAsync(null, "_names_u_");
        Assert.Equal(["_id", "v_", "__w"], table!.Columns.Select(c => c.ColumnName));
        var plan = await db.GetTableReconciliationPlanAsync(model);
        Assert.Empty(plan.Additions);
        Assert.Empty(plan.Drift);

        Assert.True(await db.CreateColumnIfNotExistsAsync(null, "_names_u_", "_c", typeof(int), isNullable: true));
        Assert.True(await db.RenameColumnIfExistsAsync(null, "_names_u_", "_c", "c_"));
        Assert.True(await db.DropColumnIfExistsAsync(null, "_names_u_", "c_"));

        // A table that an earlier version created without the underscores gets them with a declared rename
        Assert.True(await db.RenameTableIfExistsAsync(null, "_names_u_", "names_u"));
        var renamed = new DmTable(null, "_names_u_", [.. model.Columns]) { PreviousNames = ["names_u"] };
        await db.ReconcileTableAsync(renamed);
        Assert.True(await db.DoesTableExistAsync(null, "_names_u_"));
        Assert.False(await db.DoesTableExistAsync(null, "names_u"));

        await db.DropTableIfExistsAsync(null, "_names_u_");
    }
}

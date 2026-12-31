using System.Data;
using Dapper;
using MJCZone.DapperMatic.DataAnnotations;
using MJCZone.DapperMatic.Migrations;
using MJCZone.DapperMatic.Models;

namespace MJCZone.DapperMatic.Tests;

public abstract partial class DatabaseMethodsTests
{
    // What a text in SQL can trip over
    private const string OddComment =
        "It's a \"test\" with \\ and \\' and\nAUTO_INCREMENT, COMMENT 'x', @p ?x :y ünï {=z};--";

    [DmTable(tableName: "cm_items", comment: "The items that we sell")]
    private sealed class CmItem
    {
        [DmColumn("id", isPrimaryKey: true, isAutoIncrement: true, comment: "Number of the item")]
        public int Id { get; set; }

        [DmColumn(
            "name",
            length: 50,
            defaultExpression: "'COMMENT'",
            checkExpression: "name <> 'x'",
            comment: OddComment
        )]
        public string Name { get; set; } = string.Empty;

        [DmColumn("price")]
        public decimal Price { get; set; }
    }

    private static async Task<string?> CmGetAsync(IDbConnection db, string? column = null)
    {
        var table = (await db.GetTableAsync(null, "cm_items"))!;
        return column is null ? table.Comment : table.Columns.Single(c => c.ColumnName == column).Comment;
    }

    [Fact]
    protected virtual async Task Comments_are_created_and_read_Async()
    {
        using var db = await OpenConnectionAsync();
        await db.DropTableIfExistsAsync(null, "cm_items");
        Assert.True(await db.CreateTableIfNotExistsAsync<CmItem>());
        var kept = db.SupportsComments();
        Assert.Equal(db.GetDbProviderType() != DbProviderType.Sqlite, kept);

        Assert.Equal(kept ? "The items that we sell" : null, await CmGetAsync(db));
        Assert.Equal(kept ? "Number of the item" : null, await CmGetAsync(db, "id"));
        Assert.Equal(kept ? OddComment : null, await CmGetAsync(db, "name"));
        Assert.Null(await CmGetAsync(db, "price"));
        await AssertCreatesTheSameAgainAsync(db, null, "cm_items");

        // The rest of the columns is as it was
        await db.ExecuteAsync("INSERT INTO cm_items (price) VALUES (1)");
        Assert.Equal("COMMENT", await db.ExecuteScalarAsync<string>("SELECT name FROM cm_items WHERE id = 1"));
        var plan = await db.GetTableReconciliationPlanAsync<CmItem>(applySafeAlterations: true, updateComments: true);
        Assert.Empty(plan.Drift);
        Assert.False(plan.HasChanges);
        await db.DropTableIfExistsAsync(null, "cm_items");
    }

    [Fact]
    protected virtual async Task Comments_can_be_changed_and_removed_Async()
    {
        using var db = await OpenConnectionAsync();
        await db.DropTableIfExistsAsync(null, "cm_items");
        await db.CreateTableIfNotExistsAsync<CmItem>();
        var kept = db.SupportsComments();

        Assert.Equal(kept, await db.AlterTableCommentIfExistsAsync<CmItem>(OddComment));
        Assert.Equal(kept, await db.AlterColumnCommentIfExistsAsync(typeof(CmItem), "NAME", "short"));
        Assert.Equal(kept, await db.AlterColumnCommentIfExistsAsync<CmItem>("price", OddComment));
        Assert.Equal(kept, await db.AlterColumnCommentIfExistsAsync(null, "cm_items", "id", null));
        Assert.Equal(kept ? OddComment : null, await CmGetAsync(db));
        Assert.Equal(kept ? "short" : null, await CmGetAsync(db, "name"));
        Assert.Equal(kept ? OddComment : null, await CmGetAsync(db, "price"));
        Assert.Null(await CmGetAsync(db, "id"));

        if (kept && db.GetDbProviderType() != DbProviderType.MySql)
        {
            // The connection of the MySQL 5.7 tests does not send these characters
            await db.AlterTableCommentIfExistsAsync(null, "cm_items", "漢字");
            Assert.Equal("漢字", await CmGetAsync(db));
        }

        await db.AlterTableCommentIfExistsAsync(null, "cm_items", string.Empty);
        await db.AlterColumnCommentIfExistsAsync(null, "cm_items", "price", string.Empty);
        Assert.Null(await CmGetAsync(db));
        Assert.Null(await CmGetAsync(db, "price"));
        Assert.Equal(kept ? "short" : null, await CmGetAsync(db, "name"));

        Assert.False(await db.AlterTableCommentIfExistsAsync(null, "cm_missing", "x"));
        Assert.False(await db.AlterColumnCommentIfExistsAsync(null, "cm_items", "missing", "x"));

        // Columns keep their numbers, defaults and checks
        await db.ExecuteAsync("INSERT INTO cm_items (price) VALUES (1)");
        await db.ExecuteAsync("INSERT INTO cm_items (price) VALUES (1)");
        Assert.Equal(2, await db.ExecuteScalarAsync<int>("SELECT MAX(id) FROM cm_items WHERE name = 'COMMENT'"));
        Assert.DoesNotContain(
            (await db.GetTableReconciliationPlanAsync<CmItem>()).Drift,
            d => !d.ToString()!.Contains("comment")
        );
        await db.DropTableIfExistsAsync(null, "cm_items");
    }

    [Fact]
    protected virtual async Task Comments_stay_when_a_column_changes_Async()
    {
        using var db = await OpenConnectionAsync();
        await db.DropTableIfExistsAsync(null, "cm_items");
        await db.CreateTableIfNotExistsAsync<CmItem>();
        var kept = db.SupportsComments();
        await db.CreateColumnIfNotExistsAsync(
            null,
            "cm_items",
            "extra",
            typeof(string),
            length: 10,
            comment: "Added later"
        );
        await db.CreateColumnIfNotExistsAsync(
            null,
            "cm_items",
            "total",
            typeof(decimal),
            isNullable: true,
            generatedExpression: "price * 2",
            isStored: true,
            comment: "Computed"
        );
        Assert.Equal(kept ? "Added later" : null, await CmGetAsync(db, "extra"));
        Assert.Equal(kept ? "Computed" : null, await CmGetAsync(db, "total"));

        await db.AlterColumnIfExistsAsync(null, "cm_items", "extra", "varchar(20)", isNullable: true);
        await db.RenameColumnIfExistsAsync(null, "cm_items", "extra", "more");
        await db.AlterGeneratedColumnIfExistsAsync(null, "cm_items", "total", "price * 3", isStored: true);
        Assert.Equal(kept ? "Added later" : null, await CmGetAsync(db, "more"));
        Assert.Equal(kept ? "Computed" : null, await CmGetAsync(db, "total"));
        if (kept)
        {
            await db.AlterColumnCommentIfExistsAsync(null, "cm_items", "total", "Again");
            Assert.Equal("Again", await CmGetAsync(db, "total"));
        }

        await db.ExecuteAsync("INSERT INTO cm_items (price) VALUES (1)");
        Assert.Equal(3, await db.ExecuteScalarAsync<int>("SELECT total FROM cm_items"));
        await db.DropTableIfExistsAsync(null, "cm_items");
    }

    [Fact]
    protected virtual async Task Comments_are_reconciled_Async()
    {
        using var db = await OpenConnectionAsync();
        await db.DropTableIfExistsAsync(null, "cm_items");
        static DmTable Model(string? table, string? id, string? note) =>
            new(
                null,
                "cm_items",
                [
                    new DmColumn("id", typeof(int), isPrimaryKey: true) { Comment = id },
                    new DmColumn("note", typeof(int)) { Comment = note },
                ]
            )
            {
                Comment = table,
            };
        await db.CreateTableIfNotExistsAsync(Model("t", "i", "n"));
        if (!db.SupportsComments())
        {
            var ignored = await db.GetTableReconciliationPlanAsync(Model("other", "other", null), updateComments: true);
            Assert.Empty(ignored.Drift);
            Assert.False(ignored.HasChanges);
            await db.DropTableIfExistsAsync(null, "cm_items");
            return;
        }

        // What the model does not declare is not compared
        Assert.Empty((await db.GetTableReconciliationPlanAsync(Model(null, null, null))).Drift);

        var model = Model("t2", "i", string.Empty);
        var reported = await db.ReconcileTableAsync(model);
        Assert.Equal(["comment 'n'", "comment 't'"], reported.Drift.Select(d => d.Actual).Order());
        Assert.False(reported.Changed);

        var result = await db.ReconcileTableAsync(model, updateComments: true);
        Assert.Empty(result.Drift);
        Assert.Empty(result.Blocked);
        Assert.Equal(
            ["Column 'note': comment 'n' is now (none)", "Table: comment 't' is now 't2'"],
            result.UpdatedComments.Select(u => u.ToString()).Order()
        );
        Assert.Equal(("t2", null), (await CmGetAsync(db), await CmGetAsync(db, "note")));
        Assert.False((await db.ReconcileTableAsync(model, updateComments: true)).Changed);

        // The migrator changes them unless it is told not to
        var options = new DmMigrationOptions { TableStateTableName = "cm_state", UpdateComments = false };
        await db.DropTableIfExistsAsync(null, "cm_state");
        var migrated = await new DmMigrator(options).AddTable(Model("t3", null, null)).MigrateAsync(db);
        Assert.Equal("t2", await CmGetAsync(db));
        Assert.Single(migrated.Tables.Single().Reconciliation!.Drift);
        options.UpdateComments = true;
        await new DmMigrator(options).AddTable(Model("t4", null, "again")).MigrateAsync(db);
        Assert.Equal(("t4", "again"), (await CmGetAsync(db), await CmGetAsync(db, "note")));
        await db.DropTableIfExistsAsync(null, "cm_state");
        await db.DropTableIfExistsAsync(null, "cm_items");

        // Also on a table with a foreign key, which the migrator creates in two steps
        var child = new DmTable(
            null,
            "cm_children",
            [new DmColumn("id", typeof(int), isPrimaryKey: true), new DmColumn("item_id", typeof(int))],
            foreignKeyConstraints:
            [
                new DmForeignKeyConstraint(
                    null,
                    "cm_children",
                    "fk_cm_children_item",
                    [new DmOrderedColumn("item_id")],
                    "cm_items",
                    [new DmOrderedColumn("id")]
                ),
            ]
        )
        {
            Comment = "child",
        };
        await new DmMigrator(options).AddTable(child).AddTable(Model("parent", null, null)).MigrateAsync(db);
        Assert.Equal("child", (await db.GetTableAsync(null, "cm_children"))!.Comment);
        await db.DropTableIfExistsAsync(null, "cm_children");
        await db.DropTableIfExistsAsync(null, "cm_state");
        await db.DropTableIfExistsAsync(null, "cm_items");
    }

    [Theory]
    [InlineData("int NOT NULL", "int NOT NULL COMMENT 'x'")]
    [InlineData(
        "longtext DEFAULT NULL CHECK (json_valid(`d`))",
        "longtext DEFAULT NULL COMMENT 'x' CHECK (json_valid(`d`))"
    )]
    [InlineData("int COMMENT 'it''s CHECK (1)' CHECK (`a` > 1)", "int COMMENT 'x' CHECK (`a` > 1)")]
    [InlineData("varchar(9) DEFAULT ' CHECK (1)'", "varchar(9) DEFAULT ' CHECK (1)' COMMENT 'x'")]
    public void A_comment_comes_before_the_check_of_a_column(string definition, string expected) =>
        Assert.Equal(expected, Providers.MySql.MySqlMethods.RestateComment(definition, "COMMENT 'x'"));

    [Fact]
    protected virtual async Task A_json_column_can_have_a_comment_Async()
    {
        using var db = await OpenConnectionAsync();
        await db.DropTableIfExistsAsync(null, "cm_items");
        var column = new DmColumn("data", typeof(System.Text.Json.JsonDocument), isNullable: true) { Comment = "Json" };
        await db.CreateTableIfNotExistsAsync(new DmTable(null, "cm_items", [new DmColumn("id", typeof(int)), column]));
        Assert.Equal(db.SupportsComments() ? "Json" : null, await CmGetAsync(db, "data"));
        await db.DropTableIfExistsAsync(null, "cm_items");
    }
}

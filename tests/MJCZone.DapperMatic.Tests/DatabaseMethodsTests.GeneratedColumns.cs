using System.Data;
using Dapper;
using MJCZone.DapperMatic.DataAnnotations;
using MJCZone.DapperMatic.Migrations;
using MJCZone.DapperMatic.Models;

namespace MJCZone.DapperMatic.Tests;

/// <summary>
/// Columns that the database calculates from other columns.
/// </summary>
public abstract partial class DatabaseMethodsTests
{
    [DmTable(tableName: "gc_orders")]
    private sealed class GcOrder
    {
        [DmColumn("id", isPrimaryKey: true)]
        public int Id { get; set; }

        [DmColumn("price", precision: 10, scale: 2)]
        public decimal Price { get; set; }

        [DmColumn("quantity")]
        public int Quantity { get; set; }

        [DmColumn("total", precision: 12, scale: 2, isNullable: true, generatedExpression: "price * quantity")]
        public decimal? Total { get; set; }

        [DmColumn("total_stored", precision: 12, scale: 2, generatedExpression: "price * quantity", isStored: true)]
        public decimal TotalStored { get; set; }
    }

    private static DmColumn GcColumn(string name, string expression, bool isStored = false, bool isNullable = true) =>
        new(name, typeof(int), isNullable: isNullable, generatedExpression: expression, isStored: isStored);

    private static DmTable GcTable(params DmColumn[] columns) =>
        new(
            null,
            "gc_lines",
            [
                new DmColumn("id", typeof(int), isPrimaryKey: true),
                new DmColumn("price", typeof(int)),
                new DmColumn("quantity", typeof(int)),
                .. columns,
            ]
        );

    private static async Task GcInsertAsync(IDbConnection db)
    {
        await db.ExecuteAsync("INSERT INTO gc_lines (id, price, quantity) VALUES (1, 10, 3)");
        await db.ExecuteAsync("INSERT INTO gc_lines (id, price, quantity) VALUES (2, 7, 2)");
    }

    private static async Task AssertGcTotalsAsync(IDbConnection db, int[] expected, string column = "total")
    {
        var actual = await db.QueryAsync<int>($"SELECT {column} FROM gc_lines ORDER BY id");
        Assert.Equal(expected, actual.ToArray());
    }

    private static async Task<bool> GcSupportsVirtualAsync(IDbConnection db) =>
        db.GetDbProviderType() != DbProviderType.PostgreSql || await db.GetDatabaseVersionAsync() >= new Version(18, 0);

    [Fact]
    protected virtual async Task Generated_columns_are_created_and_read_back_Async()
    {
        using var db = await OpenConnectionAsync();
        await db.DropTableIfExistsAsync(null, "gc_orders");
        await db.CreateTableIfNotExistsAsync<GcOrder>();
        await db.ExecuteAsync("INSERT INTO gc_orders (id, price, quantity) VALUES (1, 2.5, 3)");
        var order = await db.QuerySingleAsync<GcOrder>("SELECT id, price, quantity, total, total_stored AS TotalStored FROM gc_orders");
        Assert.Equal((7.5m, 7.5m), (order.Total!.Value, order.TotalStored));

        var read = (await db.GetTableAsync<GcOrder>())!;
        var total = read.Columns.Single(c => c.ColumnName == "total");
        var stored = read.Columns.Single(c => c.ColumnName == "total_stored");
        Assert.Contains("price", total.GeneratedExpression);
        Assert.Equal(!await GcSupportsVirtualAsync(db), total.IsStored);
        Assert.True(stored.IsStored);
        Assert.True(total.IsNullable);
        Assert.Null(total.DefaultExpression);
        Assert.Empty(read.DefaultConstraints);
        Assert.Null(read.Columns.Single(c => c.ColumnName == "price").GeneratedExpression);

        var plan = await db.GetTableReconciliationPlanAsync<GcOrder>(updateGeneratedColumns: true);
        Assert.Empty(plan.Drift);
        Assert.False(plan.HasChanges);
        await AssertCreatesTheSameAgainAsync(db, null, "gc_orders");
    }

    [Fact]
    protected virtual async Task Generated_columns_with_text_and_constraints_are_the_same_again_Async()
    {
        using var db = await OpenConnectionAsync();
        await db.DropTableIfExistsAsync(null, "gc_texts");
        var label = new DmColumn(
            "label",
            typeof(string),
            length: 60,
            isNullable: true,
            isStored: true,
            generatedExpressionFunc: p =>
                p switch
                {
                    DbProviderType.SqlServer => "name + N' it''s (new)'",
                    DbProviderType.MySql => "concat(name, ' it''s (new)')",
                    _ => "name || ' it''s (new)'",
                }
        );
        var model = new DmTable(
            null,
            "gc_texts",
            [
                new DmColumn("id", typeof(int), isPrimaryKey: true),
                new DmColumn("name", typeof(string), length: 40),
                label,
                new DmColumn("twice", typeof(int), isUnique: true, isStored: true, generatedExpression: "id * 2"),
                new DmColumn("thrice", typeof(int), isNullable: true, isStored: true, generatedExpression: "id * 3", checkExpression: "thrice > 0"),
            ],
            indexes: [new DmIndex("ix_gc_texts", [new("thrice"), new("name")])]
        );
        await db.CreateTableIfNotExistsAsync(model);
        await db.ExecuteAsync("INSERT INTO gc_texts (id, name) VALUES (2, 'Ann')");
        Assert.Equal(("Ann it's (new)", 4, 6), await db.QuerySingleAsync<(string, int, int)>("SELECT label, twice, thrice FROM gc_texts"));

        var plan = await db.GetTableReconciliationPlanAsync(model, applySafeAlterations: true, updateGeneratedColumns: true);
        Assert.True(plan.Drift.Count == 0, string.Join("\n", plan.Drift));
        Assert.False(plan.HasChanges, string.Join("; ", [.. plan.Additions, .. plan.GeneratedColumnUpdates, .. plan.Alterations]));
        await AssertCreatesTheSameAgainAsync(db, null, "gc_texts");
    }

    [Fact]
    protected virtual async Task Changing_a_generated_column_keeps_what_uses_it_Async()
    {
        using var db = await OpenConnectionAsync();
        await db.DropTableIfExistsAsync(null, "gc_lines");
        DmTable Model(string expression)
        {
            var model = GcTable(GcColumn("total", expression, isStored: true), new DmColumn("note", typeof(string), length: 10, isNullable: true));
            model.UniqueConstraints.Add(new DmUniqueConstraint("uc_gc_total", [new("total"), new("quantity")]));
            model.CheckConstraints.Add(new DmCheckConstraint(null, "ck_gc_total", "total > quantity"));
            model.Indexes.Add(new DmIndex("ix_gc_total", [new("quantity"), new("total", DmColumnOrder.Descending)]));
            return model;
        }

        await db.CreateTableIfNotExistsAsync(Model("price * quantity"));
        await GcInsertAsync(db);

        // Without the parameter it is only reported
        var changed = Model("price * quantity + 100");
        var off = await db.ReconcileTableAsync(changed);
        Assert.Equal("total", Assert.Single(off.Drift).Name);
        Assert.False(off.Changed);
        await AssertGcTotalsAsync(db, [30, 14]);

        var on = await db.ReconcileTableAsync(changed, updateGeneratedColumns: true);
        Assert.All(on.Blocked, b => Assert.True(b.Unsupported, b.ToString()));
        Assert.Equal("total", Assert.Single(on.UpdatedGeneratedColumns).ColumnName);
        Assert.True(on.Changed);
        await AssertGcTotalsAsync(db, [130, 114]);

        var read = (await db.GetTableAsync(null, "gc_lines"))!;
        Assert.Contains(read.UniqueConstraints, c => c.ConstraintName == "uc_gc_total" && c.Columns.Count == 2);
        Assert.Contains(read.Indexes, i => i.IndexName == "ix_gc_total" && i.Columns.Count == 2);
        if (await db.SupportsCheckConstraintsAsync())
        {
            Assert.Contains(read.CheckConstraints, c => c.ConstraintName == "ck_gc_total");
        }

        var again = await db.GetTableReconciliationPlanAsync(changed, updateGeneratedColumns: true);
        Assert.Empty(again.Drift);
        Assert.False(again.HasChanges);
    }

    [Fact]
    protected virtual async Task A_generated_column_can_be_stored_afterwards_Async()
    {
        using var db = await OpenConnectionAsync();
        await db.DropTableIfExistsAsync(null, "gc_lines");
        await db.CreateTableIfNotExistsAsync(GcTable(GcColumn("total", "price * quantity"), GcColumn("extra", "price + 1")));
        await GcInsertAsync(db);

        var stored = GcTable(GcColumn("total", "price * quantity", isStored: true), GcColumn("extra", "price + 1"));
        var result = await db.ReconcileTableAsync(stored, updateGeneratedColumns: true);
        Assert.True(result.Blocked.Count == 0, string.Join("\n", result.Blocked));
        Assert.Equal(await GcSupportsVirtualAsync(db), result.UpdatedGeneratedColumns.Count == 1);
        Assert.True((await db.GetColumnAsync(null, "gc_lines", "total"))!.IsStored);
        await AssertGcTotalsAsync(db, [30, 14]);

        // One that is stored stays stored when the model does not ask for it
        Assert.True(await db.AlterGeneratedColumnIfExistsAsync(null, "gc_lines", "total", "price * quantity * 2"));
        Assert.True((await db.GetColumnAsync(null, "gc_lines", "total"))!.IsStored);
        await AssertGcTotalsAsync(db, [60, 28]);

        // And one that is not stored gets another expression
        Assert.True(await db.AlterGeneratedColumnIfExistsAsync(null, "gc_lines", "extra", "price + 2"));
        Assert.Equal(!await GcSupportsVirtualAsync(db), (await db.GetColumnAsync(null, "gc_lines", "extra"))!.IsStored);
        await AssertGcTotalsAsync(db, [12, 9], "extra");
        Assert.False(await db.AlterGeneratedColumnIfExistsAsync(null, "gc_lines", "nothing", "price"));
    }

    [Fact]
    protected virtual async Task Ordinary_columns_are_not_turned_into_generated_ones_Async()
    {
        using var db = await OpenConnectionAsync();
        await db.DropTableIfExistsAsync(null, "gc_lines");
        await db.CreateTableIfNotExistsAsync(
            GcTable(new DmColumn("total", typeof(int), isNullable: true), GcColumn("extra", "price + 1"))
        );
        await GcInsertAsync(db);
        await db.ExecuteAsync("UPDATE gc_lines SET total = 5");

        var model = GcTable(GcColumn("total", "price * quantity"), new DmColumn("extra", typeof(int), isNullable: true));
        var result = await db.ReconcileTableAsync(model, applySafeAlterations: true, updateGeneratedColumns: true);
        Assert.False(result.Changed);
        Assert.Equal(["extra", "total"], result.Drift.Select(d => d.Name).Order());
        await AssertGcTotalsAsync(db, [5, 5]);
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            db.AlterGeneratedColumnIfExistsAsync(null, "gc_lines", "total", "price")
        );

        var column = GcColumn("wrong", "price");
        column.DefaultExpression = "1";
        await Assert.ThrowsAsync<ArgumentException>(() => db.ReconcileTableAsync(GcTable(column)));
        column.TableName = "gc_lines";
        await Assert.ThrowsAsync<ArgumentException>(() => db.CreateColumnIfNotExistsAsync(column));
        await Assert.ThrowsAsync<ArgumentException>(() =>
            db.AlterGeneratedColumnIfExistsAsync(null, "gc_lines", "extra", "price); DROP TABLE gc_lines; --")
        );
    }

    [Fact]
    protected virtual async Task Generated_columns_can_be_added_altered_and_dropped_Async()
    {
        using var db = await OpenConnectionAsync();
        await db.DropTableIfExistsAsync(null, "gc_lines");
        await db.CreateTableIfNotExistsAsync(GcTable());
        await GcInsertAsync(db);

        Assert.True(await db.CreateColumnIfNotExistsAsync(null, "gc_lines", "total", typeof(int), generatedExpression: "price * quantity"));
        Assert.True(
            await db.CreateColumnIfNotExistsAsync(
                null, "gc_lines", "summed", typeof(int), isNullable: false, isIndexed: true, generatedExpression: "price + quantity", isStored: true
            )
        );
        await AssertGcTotalsAsync(db, [30, 14]);
        await AssertGcTotalsAsync(db, [13, 9], "summed");
        await AssertCreatesTheSameAgainAsync(db, null, "gc_lines");
        await GcInsertAsync(db);

        var column = GcColumn("total", "price * quantity * 3");
        column.TableName = "gc_lines";
        Assert.True(await db.AlterColumnIfExistsAsync(column));
        await AssertGcTotalsAsync(db, [90, 42]);

        var name = "total";
        if (db.GetDbProviderType() == DbProviderType.SqlServer)
        {
            // SQL Server does not rename a computed column
            var renamed = GcTable(new DmColumn("grand_total", typeof(int), isNullable: true, generatedExpression: "price * quantity * 3") { PreviousNames = [name] });
            var refused = await db.ReconcileTableAsync(renamed, updateGeneratedColumns: true);
            Assert.Contains("cannot rename a generated column", Assert.Single(refused.Blocked).Note);
            Assert.False(refused.Changed);
        }
        else
        {
            name = "grand_total";
            Assert.True(await db.RenameColumnIfExistsAsync(null, "gc_lines", "total", name));
        }

        Assert.NotNull((await db.GetColumnAsync(null, "gc_lines", name))!.GeneratedExpression);
        Assert.True(await db.DropColumnIfExistsAsync(null, "gc_lines", name));
        Assert.True(await db.DropColumnIfExistsAsync(null, "gc_lines", "summed"));
        var last = (await db.GetTableAsync(null, "gc_lines"))!;
        Assert.Equal(3, last.Columns.Count);
        Assert.Empty(last.Indexes);
    }

    [Fact]
    protected virtual async Task An_expression_can_change_together_with_the_columns_that_it_uses_Async()
    {
        using var db = await OpenConnectionAsync();
        await db.DropTableIfExistsAsync(null, "gc_lines");
        var first = GcTable(GcColumn("total", "price - discount", isStored: true), GcColumn("half", "discount / 2"));
        first.Columns.Insert(1, new DmColumn("discount", typeof(int), isNullable: true));
        await db.CreateTableIfNotExistsAsync(first);
        await GcInsertAsync(db);

        // Declared before the column that it uses, and without the one that it used
        var second = GcTable();
        second.Columns.Insert(0, GcColumn("doubled", "bonus * 2", isStored: true));
        second.Columns.Insert(0, GcColumn("total", "price + bonus", isStored: true));
        second.Columns.Add(new DmColumn("bonus", typeof(int), isNullable: false, defaultExpression: "4"));
        second.DroppedColumns = ["discount", "half"];
        var result = await db.ReconcileTableAsync(second, applyDrops: true, updateGeneratedColumns: true);
        Assert.True(result.Blocked.Count == 0, string.Join("\n", result.Blocked));
        Assert.Equal(["discount", "half"], result.Dropped.Where(d => d.ElementType == DmSchemaElementType.Column).Select(d => d.Name).Order());
        await AssertGcTotalsAsync(db, [14, 11]);
        await AssertGcTotalsAsync(db, [8, 8], "doubled");

        // A column that a generated one still uses stays
        var third = GcTable(GcColumn("total", "price + bonus", isStored: true), GcColumn("doubled", "bonus * 2", isStored: true));
        third.DroppedColumns = ["bonus"];
        var refused = await db.ReconcileTableAsync(third, applyDrops: true, updateGeneratedColumns: true);
        Assert.Contains("generated column", Assert.Single(refused.Blocked).Note);
        Assert.False(refused.Changed);
    }

    [Fact]
    protected virtual async Task Renaming_a_column_that_a_generated_one_uses_Async()
    {
        using var db = await OpenConnectionAsync();
        await db.DropTableIfExistsAsync(null, "gc_lines");
        await db.CreateTableIfNotExistsAsync(GcTable(GcColumn("total", "price * quantity")));
        await GcInsertAsync(db);

        var model = GcTable(GcColumn("total", "cost * quantity + 1"));
        model.Columns[1] = new DmColumn("cost", typeof(int)) { PreviousNames = ["price"] };
        var result = await db.ReconcileTableAsync(model, updateGeneratedColumns: true);
        var version = (await db.ExecuteScalarAsync<string>(db.GetDbProviderType() == DbProviderType.Sqlite ? "SELECT ''" : "SELECT version()".Replace("version()", db.GetDbProviderType() == DbProviderType.SqlServer ? "''" : "version()")))!;
        if (db.GetDbProviderType() == DbProviderType.SqlServer || (db.GetDbProviderType() == DbProviderType.MySql && !version.Contains("MariaDB")))
        {
            // Neither renames a column that a generated one uses
            Assert.Contains(result.Blocked, b => b.Name == "cost" && b.Note!.Contains("total"));
            await AssertGcTotalsAsync(db, [30, 14]);
            return;
        }

        Assert.True(result.Blocked.Count == 0, string.Join("\n", result.Blocked));
        Assert.Equal("total", Assert.Single(result.UpdatedGeneratedColumns).ColumnName);
        await AssertGcTotalsAsync(db, [31, 15]);
        Assert.False((await db.GetTableReconciliationPlanAsync(model, updateGeneratedColumns: true)).HasChanges);
    }

    [Fact]
    protected virtual async Task Migrator_updates_a_generated_column_that_changed_in_the_model_Async()
    {
        using var db = await OpenConnectionAsync();
        await db.DropTableIfExistsAsync(null, "gc_lines");
        await db.DropTableIfExistsAsync(null, "gc_ledger");
        var log = new List<string>();
        DmMigrator Migrator(DmTable model, bool update = true) =>
            new DmMigrator(
                new DmMigrationOptions
                {
                    TableStateTableName = "gc_ledger",
                    UpdateGeneratedColumns = update,
                    Log = e => log.Add(e.Message),
                }
            ).AddTable(model);

        var first = GcTable(GcColumn("total", "price * quantity"));
        await Migrator(first).MigrateAsync(db);
        await GcInsertAsync(db);

        var second = GcTable(GcColumn("total", "price * quantity * 2"));
        var off = Assert.Single((await Migrator(second, update: false).MigrateAsync(db)).Tables).Reconciliation!;
        Assert.Contains(off.Drift, d => d.Name == "total");
        await AssertGcTotalsAsync(db, [30, 14]);

        var third = GcTable(GcColumn("total", "price * quantity * 3"));
        var on = Assert.Single((await Migrator(third).MigrateAsync(db)).Tables).Reconciliation!;
        Assert.Single(on.UpdatedGeneratedColumns);
        Assert.Contains(log, m => m.Contains("updated Column 'total'"));
        await AssertGcTotalsAsync(db, [90, 42]);

        // An instance of the earlier version does not put the old expression back
        var old = Assert.Single((await Migrator(second).MigrateAsync(db)).Tables);
        Assert.Equal(DmTableMigrationOutcome.Superseded, old.Outcome);
        await AssertGcTotalsAsync(db, [90, 42]);
    }

    [Fact]
    protected virtual async Task A_generated_column_stays_when_something_on_it_would_be_lost_Async()
    {
        using var db = await OpenConnectionAsync();
        var version = await db.GetDatabaseVersionAsync();
        var isPostgreSql = db.GetDbProviderType() == DbProviderType.PostgreSql;
        if (!(isPostgreSql && version.Major != 17) && db.GetDbProviderType() != DbProviderType.SqlServer)
        {
            // The others change the column in place
            return;
        }

        await db.DropTableIfExistsAsync(null, "gc_lines");
        await db.CreateTableIfNotExistsAsync(GcTable(GcColumn("total", "price * quantity")));
        await GcInsertAsync(db);
        await db.ExecuteAsync(
            isPostgreSql
                ? "GRANT SELECT (total) ON gc_lines TO PUBLIC"
                : "EXEC sp_addextendedproperty 'Owner', 'made by hand', 'SCHEMA', 'dbo', 'TABLE', 'gc_lines', 'COLUMN', 'total'"
        );

        // PostgreSQL 18 changes the expression in place, but not whether the column is stored
        var result = await db.ReconcileTableAsync(
            GcTable(GcColumn("total", "price * quantity * 2", isStored: true)),
            updateGeneratedColumns: true
        );
        Assert.Contains(isPostgreSql ? "permissions" : "extended property", Assert.Single(result.Blocked).Note);
        Assert.False(result.Changed);
        await AssertGcTotalsAsync(db, [30, 14]);
    }

    [Fact]
    protected virtual async Task Generated_columns_with_a_foreign_key_change_in_the_callers_transaction_Async()
    {
        using var db = await OpenConnectionAsync();
        await db.DropTableIfExistsAsync(null, "gc_lines");
        await db.DropTableIfExistsAsync(null, "gc_parents");
        await db.CreateTableIfNotExistsAsync(new DmTable(null, "gc_parents", [new DmColumn("id", typeof(int), isPrimaryKey: true)]));
        await db.ExecuteAsync("INSERT INTO gc_parents (id) VALUES (10), (7), (11), (8)");
        var model = GcTable(GcColumn("parent_id", "price + 0", isStored: true));
        model.ForeignKeyConstraints.Add(new DmForeignKeyConstraint("fk_gc_parent", [new("parent_id")], "gc_parents", [new("id")]));
        await db.CreateTableIfNotExistsAsync(model);
        await GcInsertAsync(db);

        if (db.GetDbProviderType() is DbProviderType.MySql or DbProviderType.Sqlite)
        {
            // Neither checks the foreign key when the expression changes
            var changed = GcTable(GcColumn("parent_id", "price + 1", isStored: true));
            changed.ForeignKeyConstraints.AddRange(model.ForeignKeyConstraints);
            var refused = await db.ReconcileTableAsync(changed, updateGeneratedColumns: true);
            Assert.Contains("fk_gc_parent", Assert.Single(refused.Blocked).Note);
            await AssertGcTotalsAsync(db, [10, 7], "parent_id");
            await db.DropTableIfExistsAsync(null, "gc_lines");
            await db.DropTableIfExistsAsync(null, "gc_parents");
            return;
        }

        using (var tx = db.BeginTransaction())
        {
            Assert.True(await db.AlterGeneratedColumnIfExistsAsync(null, "gc_lines", "parent_id", "price + 1", tx: tx));
            tx.Commit();
        }

        await AssertGcTotalsAsync(db, [11, 8], "parent_id");
        Assert.True(await db.DoesForeignKeyConstraintExistAsync(null, "gc_lines", "fk_gc_parent"));

        // The rows do not fit the new expression, so nothing changes
        await Assert.ThrowsAnyAsync<System.Data.Common.DbException>(() =>
            db.AlterGeneratedColumnIfExistsAsync(null, "gc_lines", "parent_id", "price + 50")
        );
        await AssertGcTotalsAsync(db, [11, 8], "parent_id");
        Assert.True(await db.DoesForeignKeyConstraintExistAsync(null, "gc_lines", "fk_gc_parent"));
        await db.DropTableIfExistsAsync(null, "gc_lines");
        await db.DropTableIfExistsAsync(null, "gc_parents");
    }

    [Fact]
    protected virtual async Task A_new_expression_has_to_meet_the_check_constraints_Async()
    {
        using var db = await OpenConnectionAsync();
        await db.DropTableIfExistsAsync(null, "gc_lines");
        var column = GcColumn("total", "price * quantity");
        if (db.GetDbProviderType() == DbProviderType.SqlServer)
        {
            // SQL Server has checks only on computed columns whose values are stored
            column.IsStored = true;
        }

        var model = GcTable(column);
        model.CheckConstraints.Add(new DmCheckConstraint(null, "ck_gc_total", "total > 0"));
        await db.CreateTableIfNotExistsAsync(model);
        await GcInsertAsync(db);
        if (!await db.SupportsCheckConstraintsAsync())
        {
            return;
        }

        column.GeneratedExpression = "price - 1000";
        var refused = await db.ReconcileTableAsync(model, updateGeneratedColumns: true);
        Assert.Equal("total", Assert.Single(refused.Blocked).Name);
        await AssertGcTotalsAsync(db, [30, 14]);
        Assert.True(await db.DoesCheckConstraintExistAsync(null, "gc_lines", "ck_gc_total"));
        await db.DropTableIfExistsAsync(null, "gc_lines");
    }

    [Fact]
    protected virtual async Task Sql_server_computed_columns_change_without_surprises_Async()
    {
        using var db = await OpenConnectionAsync();
        if (db.GetDbProviderType() != DbProviderType.SqlServer)
        {
            return;
        }

        await db.DropTableIfExistsAsync(null, "gc_own");
        await db.ExecuteAsync("DROP FUNCTION IF EXISTS dbo.gc_tax");
        await db.ExecuteAsync("CREATE FUNCTION dbo.gc_tax (@x int) RETURNS int WITH SCHEMABINDING AS BEGIN RETURN @x * 2 END");
        await db.ExecuteAsync(
            "CREATE TABLE gc_own (a int NULL, b int NULL, c AS (ISNULL(b, 0)) PERSISTED, d AS (dbo.gc_tax(a) * 2), e AS (a + 1))"
        );
        await db.ExecuteAsync("INSERT INTO gc_own (a, b) VALUES (1, NULL)");
        static DmTable Model(string c, string d) =>
            new(
                null,
                "gc_own",
                [
                    new DmColumn("a", typeof(int), isNullable: true),
                    new DmColumn("b", typeof(int), isNullable: true),
                    new DmColumn("c", typeof(int), isNullable: true) { GeneratedExpression = c, IsStored = true },
                    new DmColumn("d", typeof(int), isNullable: true) { GeneratedExpression = d },
                ]
            );

        // The database cannot rewrite its own function elsewhere, so nothing can be said about this one
        var unchanged = await db.ReconcileTableAsync(Model("isnull(b, 0)", "dbo.gc_tax( a ) * 2"), updateGeneratedColumns: true);
        Assert.False(unchanged.Changed);

        // The old expression was never NULL, and the new one can be
        var changed = await db.ReconcileTableAsync(Model("a + b", "dbo.gc_tax(a) * 2"), updateGeneratedColumns: true);
        Assert.Empty(changed.Blocked);
        Assert.Single(changed.UpdatedGeneratedColumns);
        Assert.Null(await db.ExecuteScalarAsync<int?>("SELECT c FROM gc_own"));

        // What is refused does not end the caller's transaction
        await db.ExecuteAsync("CREATE STATISTICS gc_stat ON gc_own (e)");
        using (var tx = db.BeginTransaction())
        {
            await db.ExecuteAsync("INSERT INTO gc_own (a, b) VALUES (5, 5)", transaction: tx);
            await Assert.ThrowsAnyAsync<System.Data.Common.DbException>(() =>
                db.AlterGeneratedColumnIfExistsAsync(null, "gc_own", "e", "a + 2", tx: tx)
            );
            tx.Commit();
        }

        Assert.Equal(2, await db.ExecuteScalarAsync<int>("SELECT COUNT(*) FROM gc_own"));

        // Neither does a unique constraint lose that it is clustered
        await db.ExecuteAsync("ALTER TABLE gc_own ADD CONSTRAINT uq_gc_own UNIQUE CLUSTERED (c, a)");
        var error = await Assert.ThrowsAnyAsync<System.Data.Common.DbException>(() =>
            db.AlterGeneratedColumnIfExistsAsync(null, "gc_own", "c", "a - b", isStored: true)
        );
        Assert.Contains("uq_gc_own", error.Message);
        await db.DropTableIfExistsAsync(null, "gc_own");
        await db.ExecuteAsync("DROP FUNCTION dbo.gc_tax");
    }

    [Fact]
    protected virtual async Task Constraints_with_options_are_not_lost_on_postgresql_Async()
    {
        using var db = await OpenConnectionAsync();
        if (db.GetDbProviderType() != DbProviderType.PostgreSql)
        {
            return;
        }

        await db.DropTableIfExistsAsync(null, "gc_own");
        await db.ExecuteAsync(
            "CREATE TABLE gc_own (a int, t int GENERATED ALWAYS AS (a * 2) STORED CONSTRAINT uq_gc_own UNIQUE DEFERRABLE)"
        );
        var change = () => db.AlterGeneratedColumnIfExistsAsync(null, "gc_own", "t", "a * 3", isStored: true);
        if ((await db.GetDatabaseVersionAsync()).Major < 17)
        {
            var error = await Assert.ThrowsAnyAsync<System.Data.Common.DbException>(change);
            Assert.Contains("uq_gc_own", error.Message);
        }
        else
        {
            Assert.True(await change());
        }

        Assert.True(await db.ExecuteScalarAsync<bool>("SELECT condeferrable FROM pg_constraint WHERE conname = 'uq_gc_own'"));
        await db.DropTableIfExistsAsync(null, "gc_own");
    }

    [Fact]
    protected virtual async Task A_versioned_table_of_mariadb_can_be_read_Async()
    {
        using var db = await OpenConnectionAsync();
        if (
            db.GetDbProviderType() != DbProviderType.MySql
            || !(await db.ExecuteScalarAsync<string>("SELECT VERSION()"))!.Contains("MariaDB")
        )
        {
            return;
        }

        await db.ExecuteAsync("DROP TABLE IF EXISTS gc_versions");
        await db.ExecuteAsync(
            "CREATE TABLE gc_versions (id int PRIMARY KEY, a timestamp(6) GENERATED ALWAYS AS ROW START, "
                + "b timestamp(6) GENERATED ALWAYS AS ROW END, PERIOD FOR SYSTEM_TIME (a, b)) WITH SYSTEM VERSIONING"
        );
        Assert.NotNull(await db.GetTablesAsync(null));
        var table = await db.GetTableAsync(null, "gc_versions");
        Output.WriteLine($"Versioned table read: {table is not null}");
        Assert.All(table?.Columns ?? [], c => Assert.Null(c.GeneratedExpression));
        await db.ExecuteAsync("DROP TABLE gc_versions");
    }
}

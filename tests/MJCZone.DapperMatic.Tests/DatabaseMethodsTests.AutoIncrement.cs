using System.Data;
using System.Data.Common;
using Dapper;
using MJCZone.DapperMatic.DataAnnotations;
using MJCZone.DapperMatic.Models;

namespace MJCZone.DapperMatic.Tests;

/// <summary>
/// Auto-incremented columns.
/// </summary>
public abstract partial class DatabaseMethodsTests
{
    private static async Task<long[]> AiInsertAsync(IDbConnection db, string table, string other = "note", int rows = 2)
    {
        for (var i = 0; i < rows; i++)
        {
            await db.ExecuteAsync($"INSERT INTO {table} ({other}) VALUES ({i + 1})");
        }

        return [.. await db.QueryAsync<long>($"SELECT id FROM {table} ORDER BY {other}")];
    }

    [Fact]
    protected virtual async Task Auto_increment_outside_a_simple_key_Async()
    {
        using var db = await OpenConnectionAsync();
        var isSqlite = db.GetDbProviderType() == DbProviderType.Sqlite;
        await db.DropTableIfExistsAsync(null, "ai_unique");
        await db.DropTableIfExistsAsync(null, "ai_composite");

        // In a unique constraint
        var unique = new DmTable(
            null,
            "ai_unique",
            [
                new DmColumn("id", typeof(int), isAutoIncrement: true),
                new DmColumn("note", typeof(int), isPrimaryKey: true),
            ],
            uniqueConstraints: [new DmUniqueConstraint(null, "ai_unique", "uc_ai", [new DmOrderedColumn("id")])]
        );

        // In a key of two columns
        var composite = new DmTable(
            null,
            "ai_composite",
            [
                new DmColumn("id", typeof(int), isPrimaryKey: true, isAutoIncrement: true),
                new DmColumn("note", typeof(int), isPrimaryKey: true),
            ]
        );

        foreach (var table in new[] { unique, composite })
        {
            if (isSqlite)
            {
                // It has only an auto-incremented primary key, and used to create a column that never got a number
                await Assert.ThrowsAnyAsync<DbException>(() => db.CreateTableIfNotExistsAsync(table));
                Assert.False(await db.DoesTableExistAsync(null, table.TableName));
                continue;
            }

            await db.CreateTableIfNotExistsAsync(table);
            Assert.True((await db.GetColumnAsync(null, table.TableName, "id"))!.IsAutoIncrement);
            Assert.Equal(new long[] { 1, 2 }, await AiInsertAsync(db, table.TableName));
            await AssertCreatesTheSameAgainAsync(db, null, table.TableName);
            await db.DropTableIfExistsAsync(null, table.TableName);
        }
    }

    [DmTable(tableName: "ai_items")]
    private sealed class AiItem
    {
        [DmColumn("id", isPrimaryKey: true, isAutoIncrement: true, autoIncrementStart: 1000, autoIncrementStep: 10)]
        public int Id { get; set; }

        [DmColumn("note")]
        public int Note { get; set; }
    }

    // MySQL and SQLite always count by one
    private static bool AiHasStep(IDbConnection db) =>
        db.GetDbProviderType() is DbProviderType.SqlServer or DbProviderType.PostgreSql;

    [Fact]
    protected virtual async Task Auto_increment_start_and_step_Async()
    {
        using var db = await OpenConnectionAsync();
        await db.DropTableIfExistsAsync(null, "ai_items");
        Assert.True(await db.CreateTableIfNotExistsAsync<AiItem>());

        var column = (await db.GetColumnAsync(null, "ai_items", "id"))!;
        Assert.Equal((1000L, AiHasStep(db) ? 10L : null), (column.AutoIncrementStart, column.AutoIncrementStep));
        await AssertCreatesTheSameAgainAsync(db, null, "ai_items");
        Assert.Equal(new long[] { 1000, AiHasStep(db) ? 1010 : 1001 }, await AiInsertAsync(db, "ai_items"));

        // Rows are no drift
        var plan = await db.GetTableReconciliationPlanAsync<AiItem>(applySafeAlterations: true);
        Assert.Empty(plan.Drift);
        Assert.False(plan.HasChanges);

        // MySQL and SQLite know only the next number, and a copy goes on from there
        var read = (await db.GetTableAsync(null, "ai_items"))!;
        Assert.Equal(AiHasStep(db) ? 1000 : 1002, read.Columns[0].AutoIncrementStart);
        await db.DropTableIfExistsAsync(null, "ai_items");
        await db.CreateTableIfNotExistsAsync(read);
        Assert.Equal(new long[] { AiHasStep(db) ? 1000 : 1002 }, await AiInsertAsync(db, "ai_items", rows: 1));
        await db.DropTableIfExistsAsync(null, "ai_items");
    }

    [Theory]
    [InlineData(null, null)]
    [InlineData(0, null)]
    [InlineData(-10, 5)]
    [InlineData(10, -5)]
    [InlineData(null, -1)]
    [InlineData(-3, -1)]
    [InlineData(5, 3)]
    protected virtual async Task Auto_increment_counts_as_declared_Async(int? start, int? step)
    {
        using var db = await OpenConnectionAsync();
        await db.DropTableIfExistsAsync(null, "ai_counts");
        var model = new DmTable(
            null,
            "ai_counts",
            [
                new DmColumn("id", typeof(int), isPrimaryKey: true, isAutoIncrement: true)
                {
                    AutoIncrementStart = start,
                    AutoIncrementStep = step,
                },
                new DmColumn("note", typeof(int)),
            ]
        );
        await db.CreateTableIfNotExistsAsync(model);
        await AssertCreatesTheSameAgainAsync(db, null, "ai_counts");
        long first = AiHasStep(db) ? start ?? 1 : Math.Max(start ?? 1, 1);
        long second = first + (AiHasStep(db) ? step ?? 1 : 1);
        Assert.Equal(new[] { first, second }, await AiInsertAsync(db, "ai_counts"));
        Assert.Empty((await db.GetTableReconciliationPlanAsync(model)).Drift);
        await db.DropTableIfExistsAsync(null, "ai_counts");
    }

    [Fact]
    protected virtual async Task Auto_increment_that_differs_is_drift_Async()
    {
        using var db = await OpenConnectionAsync();
        await db.DropTableIfExistsAsync(null, "ai_items");
        DmTable Model(bool isAutoIncrement, long? start = null, long? step = null) =>
            new(
                null,
                "ai_items",
                [
                    new DmColumn("id", typeof(int), isPrimaryKey: true, isAutoIncrement: isAutoIncrement)
                    {
                        AutoIncrementStart = start,
                        AutoIncrementStep = step,
                    },
                    new DmColumn("note", typeof(int)),
                ]
            );
        await db.CreateTableIfNotExistsAsync(Model(true, 5, 2));

        async Task<string?> DriftAsync(DmTable model)
        {
            var plan = await db.GetTableReconciliationPlanAsync(model, applySafeAlterations: true);
            Assert.False(plan.HasChanges);
            return plan.Drift.SingleOrDefault()?.Actual;
        }

        // What the model does not say is not compared
        Assert.Null(await DriftAsync(Model(true)));
        Assert.Equal(AiHasStep(db) ? "auto-increment from 5 by 2" : null, await DriftAsync(Model(true, 7)));
        Assert.Equal(AiHasStep(db) ? "auto-increment from 5 by 2" : null, await DriftAsync(Model(true, 5, 1)));
        Assert.StartsWith("auto-increment from 5", await DriftAsync(Model(false)));
        await db.DropTableIfExistsAsync(null, "ai_items");
        await db.CreateTableIfNotExistsAsync(Model(false));
        Assert.Equal("no auto-increment", await DriftAsync(Model(true)));
        await db.DropTableIfExistsAsync(null, "ai_items");
    }

    [Fact]
    protected virtual async Task Auto_increment_column_is_added_to_a_table_Async()
    {
        using var db = await OpenConnectionAsync();
        await db.DropTableIfExistsAsync(null, "ai_added");
        await db.CreateTableIfNotExistsAsync(
            new DmTable(null, "ai_added", [new DmColumn("note", typeof(int), isPrimaryKey: true)])
        );
        Task<bool> AddAsync(string name) =>
            db.CreateColumnIfNotExistsAsync(
                null,
                "ai_added",
                name,
                typeof(int),
                isAutoIncrement: true,
                isUnique: true,
                autoIncrementStart: 100,
                autoIncrementStep: 1
            );

        if (db.GetDbProviderType() == DbProviderType.Sqlite)
        {
            await Assert.ThrowsAnyAsync<DbException>(() => AddAsync("id"));
            Assert.False(await db.DoesColumnExistAsync(null, "ai_added", "id"));
            return;
        }

        Assert.True(await AddAsync("id"));
        Assert.Equal(new long[] { 100, 101 }, await AiInsertAsync(db, "ai_added"));
        if (db.GetDbProviderType() != DbProviderType.PostgreSql)
        {
            // Only one in a table, and the refusal leaves nothing behind
            await Assert.ThrowsAnyAsync<DbException>(() => AddAsync("other"));
            Assert.False(await db.DoesColumnExistAsync(null, "ai_added", "other"));
        }

        await db.DropTableIfExistsAsync(null, "ai_added");
    }

    [Fact]
    protected virtual async Task Auto_increment_with_only_an_index_Async()
    {
        using var db = await OpenConnectionAsync();
        if (db.GetDbProviderType() == DbProviderType.Sqlite)
        {
            return;
        }

        await db.DropTableIfExistsAsync(null, "ai_indexed");
        var model = new DmTable(
            null,
            "ai_indexed",
            [
                new DmColumn("id", typeof(long), isAutoIncrement: true, isNullable: true) { AutoIncrementStart = 50 },
                new DmColumn("note", typeof(int)),
            ],
            indexes: [new DmIndex(null, "ai_indexed", "ix_ai", [new DmOrderedColumn("id")])]
        );
        await db.CreateTableIfNotExistsAsync(model);
        await AssertCreatesTheSameAgainAsync(db, null, "ai_indexed");
        Assert.Equal(new long[] { 50, 51 }, await AiInsertAsync(db, "ai_indexed"));
        var plan = await db.GetTableReconciliationPlanAsync(model, applySafeAlterations: true);
        Assert.Empty(plan.Drift);
        Assert.False(plan.HasChanges);

        // Without the index, MySQL refuses it before anything is created
        await db.DropTableIfExistsAsync(null, "ai_indexed");
        model.Indexes.Clear();
        if (db.GetDbProviderType() == DbProviderType.MySql)
        {
            await Assert.ThrowsAnyAsync<DbException>(() => db.CreateTableIfNotExistsAsync(model));
            Assert.False(await db.DoesTableExistAsync(null, "ai_indexed"));
        }
    }

    [Fact]
    protected virtual async Task Auto_increment_input_is_checked_Async()
    {
        using var db = await OpenConnectionAsync();
        var noNumbers = new DmColumn("id", typeof(int), isPrimaryKey: true) { AutoIncrementStart = 5 };
        var noStep = new DmColumn("id", typeof(int), isPrimaryKey: true, isAutoIncrement: true)
        {
            AutoIncrementStep = 0,
        };
        foreach (var column in new[] { noNumbers, noStep })
        {
            await Assert.ThrowsAsync<ArgumentException>(() =>
                db.CreateTableIfNotExistsAsync(new DmTable(null, "ai_wrong", [column]))
            );
            Assert.False(await db.DoesTableExistAsync(null, "ai_wrong"));
        }
    }

    [Fact]
    protected virtual async Task Serial_columns_keep_their_start_and_step_Async()
    {
        using var db = await OpenConnectionAsync();
        if (db.GetDbProviderType() != DbProviderType.PostgreSql)
        {
            // Only PostgreSQL has serial
            return;
        }

        await db.ExecuteAsync(
            "DROP TABLE IF EXISTS ai_serial; CREATE TABLE ai_serial (id bigserial PRIMARY KEY, note int, extra smallserial)"
        );
        await db.ExecuteAsync("ALTER SEQUENCE ai_serial_id_seq START WITH 0 MINVALUE 0 INCREMENT BY 7 RESTART");
        await AssertCreatesTheSameAgainAsync(db, null, "ai_serial");
        var read = (await db.GetTableAsync(null, "ai_serial"))!;
        Assert.Equal("bigserial", read.Columns[0].GetProviderDataType(DbProviderType.PostgreSql));
        Assert.Equal((0L, 7L), (read.Columns[0].AutoIncrementStart, read.Columns[0].AutoIncrementStep));
        Assert.Null(read.Columns[2].AutoIncrementStart);
        Assert.Equal(new long[] { 0, 7 }, await AiInsertAsync(db, "ai_serial"));
        await db.DropTableIfExistsAsync(null, "ai_serial");
    }

    [Fact]
    protected virtual async Task Table_that_cannot_be_dropped_keeps_its_indexes_Async()
    {
        using var db = await OpenConnectionAsync();
        if (db.GetDbProviderType() != DbProviderType.MySql)
        {
            // MySQL commits every statement, so what was dropped before the refusal would be gone
            return;
        }

        await db.ExecuteAsync(
            """
            DROP TABLE IF EXISTS ai_children;
            DROP TABLE IF EXISTS ai_parents;
            CREATE TABLE ai_parents (id int AUTO_INCREMENT PRIMARY KEY, a int, b int UNIQUE, INDEX ix_ai_a (a));
            CREATE TABLE ai_children (id int, CONSTRAINT fk_ai FOREIGN KEY (id) REFERENCES ai_parents (id));
            """
        );
        await Assert.ThrowsAnyAsync<DbException>(() => db.DropTableIfExistsAsync(null, "ai_parents"));
        Assert.Equal(2, (await db.GetTableAsync(null, "ai_parents"))!.Indexes.Count);
        await db.DropTableIfExistsAsync(null, "ai_children");
        Assert.True(await db.DropTableIfExistsAsync(null, "ai_parents"));
        Assert.False(await db.DropTableIfExistsAsync(null, "ai_parents"));
    }

    [DmTable(tableName: "ai_grown")]
    private sealed class AiKeyed
    {
        [DmColumn("note")]
        public int Note { get; set; }

        [DmColumn("id", isPrimaryKey: true, isAutoIncrement: true, autoIncrementStart: 100)]
        public int Id { get; set; }
    }

    [DmTable(tableName: "ai_grown")]
    [DmUniqueConstraint(new[] { "id", "extra" }, "uc_ai_grown")]
    private sealed class AiUnique
    {
        [DmColumn("note")]
        public int Note { get; set; }

        [DmColumn("id", isAutoIncrement: true)]
        public int Id { get; set; }

        [DmColumn("extra", defaultExpression: "0")]
        public int Extra { get; set; }
    }

    [DmTable(tableName: "ai_grown")]
    [DmIndex(columnNames: new[] { "id" }, indexName: "ix_ai_grown")]
    private sealed class AiIndexed
    {
        [DmColumn("note")]
        public int Note { get; set; }

        [DmColumn("id", isAutoIncrement: true)]
        public int Id { get; set; }
    }

    [Theory]
    [InlineData(typeof(AiKeyed), 100)]
    [InlineData(typeof(AiUnique), 1)]
    [InlineData(typeof(AiIndexed), 1)]
    protected virtual async Task Auto_increment_column_numbers_the_rows_that_exist_Async(Type type, int first)
    {
        using var db = await OpenConnectionAsync();
        if (db.GetDbProviderType() == DbProviderType.Sqlite && type != typeof(AiKeyed))
        {
            // It numbers only a primary key
            return;
        }

        await db.DropTableIfExistsAsync(null, "ai_grown");
        await db.CreateTableIfNotExistsAsync(new DmTable(null, "ai_grown", [new DmColumn("note", typeof(int))]));
        await db.ExecuteAsync("INSERT INTO ai_grown (note) VALUES (1), (2), (3)");
        var model = DmTableFactory.GetTable(type);
        var result = await db.ReconcileTableAsync(model);
        Assert.Empty(result.Blocked);
        Assert.Equal(
            new[] { first, first + 1, first + 2 },
            await db.QueryAsync<int>("SELECT id FROM ai_grown ORDER BY id")
        );
        await db.ExecuteAsync("INSERT INTO ai_grown (note) VALUES (4)");
        Assert.Equal(first + 3, await db.ExecuteScalarAsync<int>("SELECT MAX(id) FROM ai_grown"));
        var plan = await db.GetTableReconciliationPlanAsync(model, applySafeAlterations: true);
        Assert.False(plan.HasChanges);
        Assert.Empty(plan.Drift);
        await db.DropTableIfExistsAsync(null, "ai_grown");
    }

    [Fact]
    protected virtual async Task Auto_increment_later_in_the_key_is_refused_by_MySql_Async()
    {
        using var db = await OpenConnectionAsync();
        await db.DropTableIfExistsAsync(null, "ai_order");
        var table = new DmTable(
            null,
            "ai_order",
            [new DmColumn("id", typeof(int), isAutoIncrement: true), new DmColumn("note", typeof(int))],
            new DmPrimaryKeyConstraint("pk_ai_order", [new DmOrderedColumn("note"), new DmOrderedColumn("id")])
        );
        if (db.GetDbProviderType() is DbProviderType.MySql or DbProviderType.Sqlite)
        {
            await Assert.ThrowsAnyAsync<DbException>(() => db.CreateTableIfNotExistsAsync(table));
            Assert.False(await db.DoesTableExistAsync(null, "ai_order"));
            return;
        }

        Assert.True(await db.CreateTableIfNotExistsAsync(table));
        Assert.Equal(new long[] { 1, 2 }, await AiInsertAsync(db, "ai_order"));
        await db.DropTableIfExistsAsync(null, "ai_order");
    }

    [Fact]
    protected virtual async Task Sqlite_serial_is_only_a_type_name_Async()
    {
        using var db = await OpenConnectionAsync();
        if (db.GetDbProviderType() != DbProviderType.Sqlite)
        {
            // The other databases do not accept any name as a type
            return;
        }

        await db.ExecuteAsync(
            "DROP TABLE IF EXISTS ai_named; CREATE TABLE ai_named (id serial, note int); CREATE INDEX ix_ai_named ON ai_named (id)"
        );
        Assert.False((await db.GetColumnAsync(null, "ai_named", "id"))!.IsAutoIncrement);
        var read = (await db.GetTableAsync(null, "ai_named"))!;
        await db.DropTableIfExistsAsync(null, "ai_named");
        Assert.True(await db.CreateTableIfNotExistsAsync(read));
        await db.DropTableIfExistsAsync(null, "ai_named");
    }
}

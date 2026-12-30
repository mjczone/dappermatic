using System.Data;
using System.Data.Common;
using Dapper;
using MJCZone.DapperMatic.Models;
using Xunit.Abstractions;

namespace MJCZone.DapperMatic.Tests.ProviderDDLTests;

/// <summary>
/// SQLite makes most changes to a table by building it again. Whatever the change is not about has to stay.
/// </summary>
public abstract class TableRebuildDatabaseMethodsTests(ITestOutputHelper output) : DatabaseMethodsTests(output)
{
    // Everything here is what a DmTable cannot express, or what the parser once misread
    private const string Table = """
        CREATE TABLE rb_items (
            id INTEGER PRIMARY KEY AUTOINCREMENT, -- the key, with a comma
            name TEXT,
            code TEXT COLLATE NOCASE UNIQUE ON CONFLICT REPLACE,
            "odd, name" TEXT DEFAULT 'a, (b) -- c',
            price NUMERIC(10,2) CHECK (abs(price) >= 0),
            doubled GENERATED ALWAYS AS (price * 2) STORED,
            made TEXT DEFAULT (strftime('%Y', 'now')),
            low INT DEFAULT -5,
            fancy FANCY_TYPE,
            untyped,
            parent_id INT REFERENCES rb_parents(id) ON DELETE SET NULL DEFERRABLE INITIALLY DEFERRED,
            gone INT /* going */,
            CHECK (name <> 'x' OR (low < 0)),
            CONSTRAINT ck_low CHECK (low < 100)
        )
        """;

    [Fact]
    public async Task Index_collations_survive_a_round_trip_Async()
    {
        using var db = await OpenConnectionAsync();
        DmTable Model(string table, params DmIndex[] indexes) =>
            new(
                null,
                table,
                [new DmColumn("id", typeof(int), isPrimaryKey: true), new DmColumn("name", typeof(string)), new DmColumn("code", typeof(string))],
                indexes: indexes
            );
        async Task<List<string>> DefinitionsAsync(string table) =>
            [
                .. await db.QueryAsync<string>(
                    "SELECT replace(replace(sql, 'ixlc_', 'ixl_'), 'ixl_copy', 'ixl_t') FROM sqlite_schema WHERE type = 'index' AND tbl_name = @table AND sql IS NOT NULL ORDER BY 1",
                    new { table }
                ),
            ];

        var model = Model(
            "ixl_t",
            new DmSqliteIndex("ixl_keys", [new("name", DmColumnOrder.Descending), new("code"), new("id")]) { Collations = ["nocase", null], Condition = "id > 5" },
            new DmSqliteIndex("ixl_unique", [new("code")], isUnique: true) { Collations = ["RTRIM"] },
            new DmSqliteIndex("ixl_expression", [new("lower(name)"), new("code")]) { Collations = ["NOCASE", "NOCASE"] },
            new DmIndex("ixl_plain", [new("name")])
        );
        Assert.True(await db.CreateTableIfNotExistsAsync(model));
        var plan = await db.GetTableReconciliationPlanAsync(model, replaceIndexes: true);
        Assert.False(plan.HasChanges, string.Join("; ", plan.IndexReplacements));
        Assert.Empty(plan.Drift);

        var stored = await db.GetTableAsync(null, "ixl_t");
        Assert.IsType<DmIndex>(stored!.Indexes.Single(i => i.IndexName == "ixl_plain"));
        var keys = Assert.IsType<DmSqliteIndex>(stored.Indexes.Single(i => i.IndexName == "ixl_keys"));
        Assert.Equal(["nocase", null, null], keys.Collations);

        var expected = await DefinitionsAsync("ixl_t");
        foreach (var index in stored.Indexes)
        {
            index.IndexName = index.IndexName.Replace("ixl_", "ixlc_");
            index.TableName = "ixl_copy";
        }

        Assert.True(
            await db.CreateTableIfNotExistsAsync(new DmTable(null, "ixl_copy", [.. stored.Columns], indexes: [.. stored.Indexes]))
        );
        Assert.Equal(4, expected.Count);
        Assert.Equal(expected, await DefinitionsAsync("ixl_copy"));

        // Another collation replaces the index
        model.Indexes[1] = new DmSqliteIndex("ixl_unique", [new("code")], isUnique: true) { Collations = ["NOCASE"] };
        Assert.Single((await db.ReconcileTableAsync(model, replaceIndexes: true)).ReplacedIndexes);
        Assert.False((await db.ReconcileTableAsync(model, replaceIndexes: true)).Changed);
        await Assert.ThrowsAsync<ArgumentException>(
            () => db.CreateIndexIfNotExistsAsync(new DmSqliteIndex(null, "ixl_t", "ixl_r", [new("name")]) { Collations = ["NOCASE", "NOCASE"] })
        );
    }

    [Fact]
    public async Task A_rebuild_keeps_everything_it_is_not_about_Async()
    {
        using var db = await OpenRebuildDatabaseAsync();
        var before = await GetSchemaAsync(db);

        Assert.True(await db.DropColumnIfExistsAsync(null, "rb_items", "gone"));

        var after = await GetSchemaAsync(db);
        Assert.Equal(Squeeze(before[0].Replace("gone INT /* going */,", string.Empty)), Squeeze(after[0]));
        Assert.Equal(before[1..], after[1..]);

        // The rows too, and the number of the deleted row is not given again
        var row = await db.QuerySingleAsync("SELECT * FROM rb_items");
        Assert.Null(row.name);
        Assert.Equal("Ä", row.fancy);
        Assert.Equal("any", row.untyped);
        Assert.Equal(5.0, Convert.ToDouble(row.doubled));
        await db.ExecuteAsync("INSERT INTO rb_items (name) VALUES ('next')");
        Assert.Equal(8, await db.ExecuteScalarAsync<int>("SELECT max(id) FROM rb_items"));
    }

    [Fact]
    public async Task Each_change_of_a_table_changes_only_that_Async()
    {
        using var db = await OpenRebuildDatabaseAsync();
        const string table = "rb_items";
        async Task Changes(Func<Task<bool>> change, string from, string to)
        {
            var before = await GetSchemaAsync(db);
            Assert.True(await change());
            var after = await GetSchemaAsync(db);
            Assert.Contains(Squeeze(from), Squeeze(before[0]));
            Assert.Equal(Squeeze(Squeeze(before[0]).Replace(Squeeze(from), Squeeze(to))), Squeeze(after[0]));
            Assert.Equal(before[1..], after[1..]);
        }

        await Changes(
            () => db.AlterColumnIfExistsAsync(null, table, "name", "varchar(50)", true),
            "name TEXT,",
            "name varchar(50),"
        );
        await Changes(
            () => db.AlterColumnIfExistsAsync(null, table, "low", "int", false),
            "low INT DEFAULT -5",
            "low int DEFAULT -5 NOT NULL"
        );
        await Changes(
            () => db.AlterColumnIfExistsAsync(null, table, "low", "int", true),
            "low int DEFAULT -5 NOT NULL",
            "low int DEFAULT -5 NULL"
        );
        await Changes(
            () => db.RenameCheckConstraintIfExistsAsync(null, table, "ck_low", "ck_lower"),
            "CONSTRAINT ck_low CHECK",
            "CONSTRAINT \"ck_lower\" CHECK"
        );
        await Changes(
            () => db.DropCheckConstraintIfExistsAsync(null, table, "ck_lower"),
            ", CONSTRAINT \"ck_lower\" CHECK (low < 100)",
            string.Empty
        );
        await Changes(
            () => db.CreateCheckConstraintIfNotExistsAsync(null, table, null, "ck_new", "low < 50"),
            "OR (low < 0)) )",
            "OR (low < 0)) , CONSTRAINT \"ck_new\" CHECK (low < 50) )"
        );
        var made = (await db.GetTableAsync(null, table))!.DefaultConstraints.Single(c => c.ColumnName == "made");
        Assert.Equal("strftime('%Y', 'now')", made.Expression);
        await Changes(
            () => db.DropDefaultConstraintIfExistsAsync(null, table, made.ConstraintName),
            "made TEXT DEFAULT (strftime('%Y', 'now'))",
            "made TEXT"
        );
        await Changes(
            () => db.CreateDefaultConstraintIfNotExistsAsync(null, table, "made", "df_made", "1+2"),
            "made TEXT",
            "made TEXT DEFAULT (1+2)"
        );
        var foreignKey = (await db.GetTableAsync(null, table))!.ForeignKeyConstraints.Single().ConstraintName;
        await Changes(
            () => db.DropForeignKeyConstraintIfExistsAsync(null, table, foreignKey),
            "REFERENCES rb_parents(id) ON DELETE SET NULL DEFERRABLE INITIALLY DEFERRED",
            string.Empty
        );
        var unique = (await db.GetTableAsync(null, table))!.UniqueConstraints.Single().ConstraintName;
        await Changes(
            () => db.RenameUniqueConstraintIfExistsAsync(null, table, unique, "uq_code"),
            "NOCASE UNIQUE ON",
            "NOCASE CONSTRAINT \"uq_code\" UNIQUE ON"
        );
        await Changes(
            () => db.DropUniqueConstraintIfExistsAsync(null, table, "uq_code"),
            "NOCASE CONSTRAINT \"uq_code\" UNIQUE ON CONFLICT REPLACE",
            "NOCASE"
        );
        await Changes(
            () => db.DropPrimaryKeyConstraintIfExistsAsync(null, table),
            "INTEGER PRIMARY KEY AUTOINCREMENT",
            "INTEGER"
        );

        var added = new DmColumn(null, table, "added", typeof(int), isNullable: true, isIndexed: true);
        Assert.True(await db.CreateColumnIfNotExistsAsync(added));
        var columns = (await db.GetTableAsync(null, table))!.Columns.Select(c => c.ColumnName).ToList();
        Assert.Equal("added", columns[^1]);
        Assert.Equal("price * 2", (await GetSchemaAsync(db))[0].Split("AS (")[1].Split(')')[0]);
        Assert.Contains(await db.GetIndexesAsync(null, table), i => i.Columns is [{ ColumnName: "added" }]);
    }

    [Theory]
    [InlineData("CREATE TABLE rb_t (id INTEGER PRIMARY KEY, a ANY, gone INT) STRICT", "STRICT")]
    [InlineData("CREATE TABLE rb_t (id TEXT PRIMARY KEY, gone INT) WITHOUT ROWID", "WITHOUT ROWID")]
    [InlineData("CREATE TABLE rb_t (gone INT, id INTEGER PRIMARY KEY)", ")")]
    public async Task A_rebuild_keeps_the_options_of_a_table_Async(string sql, string end)
    {
        using var db = await OpenConnectionAsync();
        if (sql.EndsWith("STRICT") && await db.GetDatabaseVersionAsync() < new Version(3, 37))
        {
            return;
        }

        await db.ExecuteAsync(sql);
        await db.ExecuteAsync("INSERT INTO rb_t (id, gone) VALUES (3, 1)");
        Assert.True(await db.DropColumnIfExistsAsync(null, "rb_t", "gone"));
        Assert.EndsWith(end, (await GetSchemaAsync(db, "rb_t"))[0]);
        Assert.Equal(3, await db.ExecuteScalarAsync<int>("SELECT id FROM rb_t"));
    }

    [Fact]
    public async Task A_column_that_is_used_elsewhere_is_not_dropped_Async()
    {
        using var db = await OpenConnectionAsync();
        await db.ExecuteAsync(
            "CREATE TABLE rb_t (id INTEGER PRIMARY KEY, a TEXT, b TEXT, c TEXT CHECK (c <> ''), CHECK (\"a\" <> 'x'))"
        );
        await db.ExecuteAsync("CREATE INDEX ix_b ON rb_t (lower(b))");
        await db.ExecuteAsync("INSERT INTO rb_t (id, a) VALUES (1, 'y')");
        var before = await GetSchemaAsync(db, "rb_t");

        await Assert.ThrowsAsync<InvalidOperationException>(() => db.DropColumnIfExistsAsync(null, "rb_t", "a"));

        Assert.Equal(before, await GetSchemaAsync(db, "rb_t"));
        Assert.Equal(1, await db.ExecuteScalarAsync<int>("SELECT count(*) FROM rb_t"));

        // Its own check goes with it, and so does an index, as on the other databases
        Assert.True(await db.DropColumnIfExistsAsync(null, "rb_t", "c"));
        Assert.True(await db.DropColumnIfExistsAsync(null, "rb_t", "b"));
        Assert.DoesNotContain(await GetSchemaAsync(db, "rb_t"), s => s.Contains("ix_b"));
    }

    [Fact]
    public async Task A_truncate_keeps_indexes_and_triggers_Async()
    {
        using var db = await OpenRebuildDatabaseAsync();
        var before = await GetSchemaAsync(db);
        Assert.True(before.Count > 4);

        Assert.True(await db.TruncateTableIfExistsAsync(null, "rb_items"));

        Assert.Equal(before, await GetSchemaAsync(db));
        Assert.Equal(0, await db.ExecuteScalarAsync<int>("SELECT count(*) FROM rb_items"));
    }

    [Fact]
    public async Task Renaming_an_index_keeps_its_definition_Async()
    {
        using var db = await OpenRebuildDatabaseAsync();
        Assert.True(await db.RenameIndexIfExistsAsync(null, "rb_items", "ux_partial", "ux_renamed"));
        Assert.Contains(
            "CREATE UNIQUE INDEX \"ux_renamed\" ON rb_items (name COLLATE NOCASE DESC) WHERE id > 5",
            await GetSchemaAsync(db)
        );
    }

    [Fact]
    public async Task Columns_of_every_kind_are_read_Async()
    {
        using var db = await OpenRebuildDatabaseAsync();
        var table = (await db.GetTableAsync(null, "rb_items"))!;
        Assert.Equal(
            [
                "id",
                "name",
                "code",
                "odd, name",
                "price",
                "doubled",
                "made",
                "low",
                "fancy",
                "untyped",
                "parent_id",
                "gone",
            ],
            table.Columns.Select(c => c.ColumnName)
        );
        Assert.All(table.Columns, c => Assert.True(c.IsNullable, c.ColumnName));
        Assert.Equal("'a, (b) -- c'", table.Columns[3].DefaultExpression);
        Assert.Equal("-5", table.Columns[7].DefaultExpression);
        Assert.Equal("FANCY_TYPE", table.Columns[8].GetProviderDataType(DbProviderType.Sqlite));
        Assert.Equal(2, table.Columns[4].Scale);
    }

    /// <summary>
    /// SQLite does not need a space between most clauses. Without one after the change, two of them could become one word.
    /// </summary>
    [Theory]
    [InlineData("a int DEFAULT(0)NOT NULL", "a int NOT NULL")]
    [InlineData("a text DEFAULT 'x'UNIQUE", "a text UNIQUE")]
    [InlineData("a text DEFAULT x'00ff' NOT NULL", "a text NOT NULL")]
    [InlineData("a real DEFAULT -1.5e-5 NOT NULL", "a real NOT NULL")]
    [InlineData("a int CONSTRAINT nn NOT NULL DEFAULT 1", "a int CONSTRAINT nn NOT NULL")]
    public async Task Dropping_a_default_leaves_the_rest_of_the_column_Async(string column, string expected)
    {
        using var db = await OpenConnectionAsync();
        await db.ExecuteAsync($"CREATE TABLE rb_t ({column})");
        await db.ExecuteAsync("INSERT INTO rb_t DEFAULT VALUES");
        var name = (await db.GetTableAsync(null, "rb_t"))!.DefaultConstraints.Single().ConstraintName;

        Assert.True(await db.DropDefaultConstraintIfExistsAsync(null, "rb_t", name));

        Assert.Equal($"CREATE TABLE rb_t ({expected} )", Squeeze((await GetSchemaAsync(db, "rb_t"))[0]));
    }

    [Fact]
    public async Task Constraints_are_changed_by_the_name_that_they_are_read_with_Async()
    {
        using var db = await OpenConnectionAsync();
        await db.ExecuteAsync(
            "CREATE TABLE rb_t (a INT CONSTRAINT nn NOT NULL UNIQUE CHECK (a > 0) CONSTRAINT ck CHECK (a < 5), CONSTRAINT pk PRIMARY KEY (a) CHECK (a <> 2))"
        );
        var table = (await db.GetTableAsync(null, "rb_t"))!;
        Assert.Equal(["ck_rb_t_a", "ck", "ck_rb_t_2"], table.CheckConstraints.Select(c => c.ConstraintName));

        Assert.False(await db.DropUniqueConstraintIfExistsAsync(null, "rb_t", "nn"));
        Assert.True(
            await db.RenameUniqueConstraintIfExistsAsync(null, "rb_t", table.UniqueConstraints[0].ConstraintName, "uq")
        );
        Assert.True(await db.DropCheckConstraintIfExistsAsync(null, "rb_t", "ck_rb_t_a"));
        Assert.True(await db.DropCheckConstraintIfExistsAsync(null, "rb_t", "ck_rb_t_1"));

        Assert.Equal(
            "CREATE TABLE rb_t (a INT CONSTRAINT nn NOT NULL CONSTRAINT \"uq\" UNIQUE CONSTRAINT ck CHECK (a < 5), CONSTRAINT pk PRIMARY KEY (a) )",
            Squeeze((await GetSchemaAsync(db, "rb_t"))[0])
        );
    }

    // SQLite accepts more than one word as a type, and the type decides how a value is stored
    [Fact]
    public async Task Reconciliation_keeps_a_type_of_several_words_Async()
    {
        using var db = await OpenConnectionAsync();
        await db.ExecuteAsync("CREATE TABLE rb_t (code NATIONAL VARCHAR(20)NOT NULL, number BIG INT)");
        await db.ExecuteAsync("INSERT INTO rb_t (code, number) VALUES ('007', 1)");
        DmTable model = new(
            null,
            "rb_t",
            [
                new DmColumn(null, "rb_t", "code", typeof(string), length: 50, isNullable: true),
                new DmColumn(null, "rb_t", "number", typeof(int), isNullable: true),
            ]
        );

        var result = await db.ReconcileTableAsync(model, applySafeAlterations: true);

        Assert.Single(result.Altered);
        Assert.Equal(
            "CREATE TABLE rb_t (code NATIONAL VARCHAR(20) NULL, number BIG INT )",
            Squeeze((await GetSchemaAsync(db, "rb_t"))[0])
        );
        Assert.Equal("007", await db.ExecuteScalarAsync<string>("SELECT code FROM rb_t"));
    }

    [Fact]
    public async Task Tables_with_unusual_names_and_options_are_read_Async()
    {
        using var db = await OpenConnectionAsync();
        await db.ExecuteAsync("CREATE TABLE virtual (a INT, gone INT)");
        await db.ExecuteAsync(
            "CREATE TABLE rb_t (\"check\" INT, \"default\" TEXT DEFAULT '''', \"unique\" INT PRIMARY KEY) WITHOUT ROWID"
        );
        Assert.True(await db.DropColumnIfExistsAsync(null, "virtual", "gone"));
        Assert.True(await db.DropColumnIfExistsAsync(null, "rb_t", "check"));
        Assert.Equal(["default", "unique"], (await db.GetTableAsync(null, "rb_t"))!.Columns.Select(c => c.ColumnName));
        if (await db.GetDatabaseVersionAsync() >= new Version(3, 37))
        {
            await db.ExecuteAsync("CREATE TABLE rb_options (id INT PRIMARY KEY, a TEXT) STRICT, WITHOUT ROWID");
            Assert.True(await db.DropColumnIfExistsAsync(null, "rb_options", "a"));
            Assert.EndsWith("STRICT, WITHOUT ROWID", (await GetSchemaAsync(db, "rb_options"))[0]);
        }
    }

    [Fact]
    public async Task Constraints_without_a_name_are_dropped_by_their_column_Async()
    {
        using var db = await OpenConnectionAsync();
        await db.ExecuteAsync("CREATE TABLE rb_t (a INT CHECK (a > 0) CHECK (a < 9), b INT UNIQUE)");

        Assert.True(await db.DropUniqueConstraintOnColumnIfExistsAsync(null, "rb_t", "b"));
        Assert.False(await db.DropUniqueConstraintOnColumnIfExistsAsync(null, "rb_t", "b"));
        Assert.True(await db.DropCheckConstraintOnColumnIfExistsAsync(null, "rb_t", "a"));

        Assert.Equal("CREATE TABLE rb_t (a INT CHECK (a < 9), b INT )", Squeeze((await GetSchemaAsync(db, "rb_t"))[0]));
    }

    // Some tools write the key like this
    [Fact]
    public async Task A_rebuild_keeps_the_last_number_of_a_key_after_the_columns_Async()
    {
        using var db = await OpenConnectionAsync();
        await db.ExecuteAsync("CREATE TABLE rb_t (id INTEGER, gone INT, a INT, PRIMARY KEY(id AUTOINCREMENT))");
        await db.ExecuteAsync("INSERT INTO rb_t (a) VALUES (1), (2), (3)");
        await db.ExecuteAsync("DELETE FROM rb_t WHERE id = 3");
        Assert.True((await db.GetTableAsync(null, "rb_t"))!.Columns[0].IsAutoIncrement);

        Assert.True(await db.DropColumnIfExistsAsync(null, "rb_t", "gone"));
        var sql = (await GetSchemaAsync(db, "rb_t"))[0];
        Assert.True(await db.AlterColumnIfExistsAsync(null, "rb_t", "a", "INT", true));

        Assert.Equal(sql, (await GetSchemaAsync(db, "rb_t"))[0]);
        await db.ExecuteAsync("INSERT INTO rb_t (a) VALUES (4)");
        Assert.Equal(4, await db.ExecuteScalarAsync<int>("SELECT max(id) FROM rb_t"));
    }

    [Fact]
    public async Task A_virtual_table_is_not_rebuilt_Async()
    {
        using var db = await OpenConnectionAsync();
        await db.ExecuteAsync("CREATE VIRTUAL TABLE rb_t USING fts4(body)");
        await db.ExecuteAsync("INSERT INTO rb_t (body) VALUES ('text')");
        await Assert.ThrowsAsync<NotSupportedException>(() =>
            db.CreateColumnIfNotExistsAsync(new DmColumn(null, "rb_t", "extra", typeof(int), isNullable: true))
        );
        Assert.Equal(1, await db.ExecuteScalarAsync<int>("SELECT count(*) FROM rb_t WHERE rb_t MATCH 'text'"));
    }

    private static string Squeeze(string sql) =>
        string.Join(' ', sql.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries)).Replace(" ,", ",");

    private static async Task<List<string>> GetSchemaAsync(IDbConnection db, string table = "rb_items") =>
        [
            .. await db.QueryAsync<string>(
                """
                SELECT sql FROM sqlite_master WHERE tbl_name = @table AND sql IS NOT NULL
                ORDER BY CASE type WHEN 'table' THEN 1 ELSE 2 END, name
                """,
                new { table }
            ),
        ];

    private async Task<IDbConnection> OpenRebuildDatabaseAsync()
    {
        var db = await OpenConnectionAsync();
        await db.ExecuteAsync("CREATE TABLE rb_parents (id INTEGER PRIMARY KEY)");
        await db.ExecuteAsync(Table);
        await db.ExecuteAsync("CREATE INDEX ix_expression ON rb_items (lower(name), low)");
        await db.ExecuteAsync("CREATE INDEX ix_plain ON rb_items (low)");
        await db.ExecuteAsync("CREATE UNIQUE INDEX ux_partial ON rb_items (name COLLATE NOCASE DESC) WHERE id > 5");
        await db.ExecuteAsync(
            "CREATE TRIGGER tr_items AFTER INSERT ON rb_items BEGIN UPDATE rb_items SET low = 1 WHERE id = new.id; END"
        );
        await db.ExecuteAsync(
            "INSERT INTO rb_items (id, price, fancy, untyped, gone) VALUES (1, 2.5, 'Ä', 'any', 1), (7, 1, NULL, NULL, 1)"
        );
        await db.ExecuteAsync("DELETE FROM rb_items WHERE id = 7");
        return db;
    }
}

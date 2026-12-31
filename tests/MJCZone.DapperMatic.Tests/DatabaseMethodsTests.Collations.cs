using System.Data;
using System.Data.Common;
using Dapper;
using MJCZone.DapperMatic.DataAnnotations;
using MJCZone.DapperMatic.Migrations;
using MJCZone.DapperMatic.Models;

namespace MJCZone.DapperMatic.Tests;

/// <summary>
/// The collations of columns.
/// </summary>
public abstract partial class DatabaseMethodsTests
{
    private const string CoAttribute = "{sqlserver:Latin1_General_BIN2,postgresql:C,mysql:utf8mb4_bin,sqlite:NOCASE}";

    [DmTable(tableName: "co_items")]
    private sealed class CoItem
    {
        [DmColumn("id", isPrimaryKey: true)]
        public int Id { get; set; }

        [DmColumn("code", length: 20, collation: CoAttribute)]
        public string Code { get; set; } = string.Empty;

        [DmColumn("label", length: 20, isNullable: true)]
        public string? Label { get; set; }
    }

    // Two collations that no test database has as its default one: "anna" and "ANNA" are equal only in the second
    private static async Task<(string Strict, string Loose)> CoNamesAsync(IDbConnection db)
    {
        switch (db.GetDbProviderType())
        {
            case DbProviderType.SqlServer:
                return ("Latin1_General_BIN2", "Latin1_General_CI_AI");
            case DbProviderType.MySql:
                return ("utf8mb4_bin", "utf8mb4_general_ci");
            case DbProviderType.PostgreSql:
                await db.ExecuteAsync(
                    "CREATE COLLATION IF NOT EXISTS co_loose (provider = icu, locale = 'und-u-ks-level2', deterministic = false)"
                );
                return ("C", "co_loose");
            default:
                return ("RTRIM", "NOCASE");
        }
    }

    private static DmColumn CoColumn(DbProviderType provider, string? collation, string name = "code") =>
        new(name, typeof(string), length: 20, collations: collation is null ? null : new() { [provider] = collation });

    private static DmTable CoTable(DmColumn code, params DmColumn[] others) =>
        new(null, "co_lines", [new DmColumn("id", typeof(int), isPrimaryKey: true), code, .. others]);

    private static async Task<string?> CoGetAsync(
        IDbConnection db,
        string column = "code",
        string table = "co_lines"
    ) => (await db.GetColumnAsync(null, table, column))!.GetCollation(db.GetDbProviderType());

    private static Task CoInsertAsync(IDbConnection db, params string[] codes) =>
        db.ExecuteAsync(
            "INSERT INTO co_lines (id, code) VALUES (@id, @code)",
            codes.Select((code, id) => new { id, code })
        );

    private static Task<int> CoCountAsync(IDbConnection db, string code) =>
        db.ExecuteScalarAsync<int>($"SELECT COUNT(*) FROM co_lines WHERE code = '{code}'");

    [Fact]
    protected virtual async Task Collations_are_created_and_read_back_Async()
    {
        using var db = await OpenConnectionAsync();
        await db.DropTableIfExistsAsync(null, "co_items");
        Assert.True(await db.CreateTableIfNotExistsAsync<CoItem>());

        Assert.NotNull(await CoGetAsync(db, "code", "co_items"));
        Assert.Null(await CoGetAsync(db, "label", "co_items"));
        Assert.Null(await CoGetAsync(db, "id", "co_items"));

        var plan = await db.GetTableReconciliationPlanAsync<CoItem>(updateCollations: true);
        Assert.Empty(plan.Drift);
        Assert.False(plan.HasChanges);
        await AssertCreatesTheSameAgainAsync(db, null, "co_items");

        // The other way to create a column
        var (strict, loose) = await CoNamesAsync(db);
        Assert.True(
            await db.CreateColumnIfNotExistsAsync(
                null,
                "co_items",
                "extra",
                typeof(string),
                length: 10,
                collation: loose
            )
        );
        Assert.Equal(loose, await CoGetAsync(db, "extra", "co_items"));
        Assert.NotEqual(strict, loose);
        await AssertCreatesTheSameAgainAsync(db, null, "co_items");
        await db.DropTableIfExistsAsync(null, "co_items");
    }

    [Fact]
    protected virtual async Task Default_collation_of_the_database_is_no_drift_Async()
    {
        using var db = await OpenConnectionAsync();
        var provider = db.GetDbProviderType();
        await db.DropTableIfExistsAsync(null, "co_lines");
        await db.CreateTableIfNotExistsAsync(CoTable(CoColumn(provider, null)));

        var name = provider switch
        {
            DbProviderType.SqlServer => "SELECT CONVERT(varchar(200), DATABASEPROPERTYEX(DB_NAME(), 'Collation'))",
            // DapperMatic creates every table with this one
            DbProviderType.MySql => "SELECT 'UTF8MB4_unicode_ci'",
            DbProviderType.PostgreSql => "SELECT 'default'",
            _ => "SELECT 'binary'",
        };
        var model = CoTable(CoColumn(provider, await db.ExecuteScalarAsync<string>(name)));
        var plan = await db.GetTableReconciliationPlanAsync(model, updateCollations: true);
        Assert.Empty(plan.Drift);
        Assert.False(plan.HasChanges);

        // A model that says nothing leaves the collation to the database
        var (strict, _) = await CoNamesAsync(db);
        Assert.True(await db.AlterColumnCollationIfExistsAsync(null, "co_lines", "code", strict));
        plan = await db.GetTableReconciliationPlanAsync(CoTable(CoColumn(provider, null)), updateCollations: true);
        Assert.Empty(plan.Drift);
        Assert.False(plan.HasChanges);
        await db.DropTableIfExistsAsync(null, "co_lines");
    }

    [Fact]
    protected virtual async Task Table_of_another_application_keeps_its_collations_Async()
    {
        using var db = await OpenConnectionAsync();
        await db.DropTableIfExistsAsync(null, "co_texts");
        await CoNamesAsync(db);
        await db.ExecuteAsync(
            db.GetDbProviderType() switch
            {
                DbProviderType.SqlServer =>
                    "CREATE TABLE co_texts (id int, a varchar(9), b char(9) COLLATE Latin1_General_CS_AS, c nvarchar(max) COLLATE Latin1_General_BIN)",
                DbProviderType.PostgreSql =>
                    "CREATE TABLE co_texts (id int, a varchar(9), b text COLLATE \"C\", c text[] COLLATE \"und-x-icu\", d name)",
                DbProviderType.MySql =>
                    "CREATE TABLE co_texts (id int, a varchar(9), b varchar(9) CHARACTER SET latin1, c text COLLATE utf8mb4_bin, d char(9), e json, f enum('a','b') COLLATE utf8mb4_bin)",
                _ =>
                    "CREATE TABLE co_texts (id int, a varchar(9), b text COLLATE NOCASE NOT NULL, c text COLLATE [rtrim])",
            }
        );
        if (db.GetDbProviderType() == DbProviderType.Sqlite)
        {
            // SQLite keeps the text of the application, so the texts are not the same
            var read = (await db.GetTableAsync(null, "co_texts"))!;
            await db.DropTableIfExistsAsync(null, "co_texts");
            await db.CreateTableIfNotExistsAsync(read);
            Assert.Equal(
                [null, null, "NOCASE", "rtrim"],
                (await db.GetTableAsync(null, "co_texts"))!.Columns.Select(c => c.GetCollation(DbProviderType.Sqlite))
            );
        }
        else if (db.GetDbProviderType() == DbProviderType.MySql)
        {
            async Task<string> GetCollationsAsync() =>
                string.Join(
                    ", ",
                    await db.QueryAsync<string>(
                        """
                        SELECT CONCAT(COLUMN_NAME, ' ', COALESCE(COLLATION_NAME, '')) FROM INFORMATION_SCHEMA.COLUMNS
                        WHERE TABLE_SCHEMA = DATABASE() AND TABLE_NAME = 'co_texts' ORDER BY ORDINAL_POSITION
                        """
                    )
                );

            // The table gets another default collation, so SHOW CREATE TABLE is not the same
            var before = await GetCollationsAsync();
            var read = (await db.GetTableAsync(null, "co_texts"))!;
            await db.DropTableIfExistsAsync(null, "co_texts");
            await db.CreateTableIfNotExistsAsync(read);
            Assert.Equal(before, await GetCollationsAsync());
        }
        else
        {
            await AssertCreatesTheSameAgainAsync(db, null, "co_texts");
        }

        await db.DropTableIfExistsAsync(null, "co_texts");
    }

    [Fact]
    protected virtual async Task Collation_changes_with_what_uses_the_column_Async()
    {
        using var db = await OpenConnectionAsync();
        var provider = db.GetDbProviderType();
        var (strict, loose) = await CoNamesAsync(db);
        await db.DropTableIfExistsAsync(null, "co_lines");
        var before = CoTable(
            CoColumn(provider, strict),
            new DmColumn("label", typeof(string), length: 20, isNullable: true)
        );
        before.UniqueConstraints.Add(
            new DmUniqueConstraint(null, "co_lines", "uc_co_code", [new DmOrderedColumn("code")])
        );
        if (await db.SupportsCheckConstraintsAsync())
        {
            before.CheckConstraints.Add(new DmCheckConstraint(null, "co_lines", null, "ck_co_code", "code <> 'x'"));
        }

        before.DefaultConstraints.Add(new DmDefaultConstraint(null, "co_lines", "code", "df_co_lines_code", "'new'"));
        before.Indexes.Add(
            new DmIndex(null, "co_lines", "ix_co_label", [new DmOrderedColumn("label"), new DmOrderedColumn("code")])
        );
        await db.CreateTableIfNotExistsAsync(before);
        await CoInsertAsync(db, "anna", "bert");
        Assert.Equal(0, await CoCountAsync(db, "ANNA"));

        var after = CoTable(CoColumn(provider, loose), before.Columns[2]);
        after.UniqueConstraints.AddRange(before.UniqueConstraints);
        after.CheckConstraints.AddRange(before.CheckConstraints);
        after.DefaultConstraints.AddRange(before.DefaultConstraints);
        after.Indexes.AddRange(before.Indexes);

        // Only reported, unless it is asked for
        var off = await db.ReconcileTableAsync(after, applySafeAlterations: true, updateGeneratedColumns: true);
        Assert.False(off.Changed);
        var drift = Assert.Single(off.Drift);
        Assert.Equal(("code", loose, strict), (drift.Name, drift.Expected, drift.Actual));
        Assert.Equal(strict, await CoGetAsync(db));

        var on = await db.ReconcileTableAsync(after, updateCollations: true);
        Assert.Empty(on.Blocked);
        Assert.Empty(on.Drift);
        Assert.Equal(
            $"Column 'code': collation {strict} is now {loose}",
            Assert.Single(on.UpdatedCollations).ToString()
        );
        Assert.True(on.Changed);
        Assert.Equal(loose, await CoGetAsync(db));
        Assert.Equal(1, await CoCountAsync(db, "ANNA"));

        // Everything is still there
        var read = (await db.GetTableAsync(null, "co_lines"))!;
        Assert.Contains(read.UniqueConstraints, u => u.ConstraintName == "uc_co_code");
        Assert.Contains(read.Indexes, i => i.IndexName == "ix_co_label");
        Assert.Contains("new", read.Columns[1].DefaultExpression);
        Assert.False(read.Columns[1].IsNullable);
        Assert.Equal(20, read.Columns[1].Length);
        await Assert.ThrowsAnyAsync<DbException>(() =>
            db.ExecuteAsync("INSERT INTO co_lines (id, code) VALUES (9, 'ANNA')")
        );
        if (await db.SupportsCheckConstraintsAsync())
        {
            await Assert.ThrowsAnyAsync<DbException>(() =>
                db.ExecuteAsync("INSERT INTO co_lines (id, code) VALUES (9, 'x')")
            );
        }

        var again = await db.GetTableReconciliationPlanAsync(after, updateCollations: true);
        Assert.Empty(again.Drift);
        Assert.False(again.HasChanges);
        await db.DropTableIfExistsAsync(null, "co_lines");
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    protected virtual async Task Collation_that_makes_rows_equal_is_refused_Async(bool inTransaction)
    {
        using var db = await OpenConnectionAsync();
        var provider = db.GetDbProviderType();
        var (strict, loose) = await CoNamesAsync(db);
        await db.DropTableIfExistsAsync(null, "co_lines");
        var before = CoTable(CoColumn(provider, strict));
        before.Indexes.Add(new DmIndex(null, "co_lines", "ix_co_code", [new DmOrderedColumn("code")], isUnique: true));
        await db.CreateTableIfNotExistsAsync(before);
        await CoInsertAsync(db, "anna", "ANNA");
        var after = CoTable(CoColumn(provider, loose));
        after.Indexes.AddRange(before.Indexes);

        using (var tx = inTransaction ? db.BeginTransaction() : null)
        {
            var result = await db.ReconcileTableAsync(after, updateCollations: true, tx: tx);
            Assert.Empty(result.UpdatedCollations);
            Assert.Equal("code", Assert.Single(result.Blocked).Name);

            // The transaction of the caller goes on
            await db.ExecuteAsync("INSERT INTO co_lines (id, code) VALUES (5, 'other')", transaction: tx);
            tx?.Commit();
        }

        Assert.Equal(strict, await CoGetAsync(db));
        Assert.Equal(3, await db.ExecuteScalarAsync<int>("SELECT COUNT(*) FROM co_lines"));
        Assert.NotNull(await db.GetIndexAsync(null, "co_lines", "ix_co_code"));
        await db.DropTableIfExistsAsync(null, "co_lines");
    }

    [Fact]
    protected virtual async Task Collation_of_a_column_in_a_foreign_key_Async()
    {
        using var db = await OpenConnectionAsync();
        var provider = db.GetDbProviderType();
        var (strict, loose) = await CoNamesAsync(db);
        await db.DropTableIfExistsAsync(null, "co_lines");
        await db.DropTableIfExistsAsync(null, "co_parents");
        var code = CoColumn(provider, strict);
        code.IsPrimaryKey = true;
        await db.CreateTableIfNotExistsAsync(new DmTable(null, "co_parents", [code]));
        DmTable Child(string collation)
        {
            var child = CoTable(CoColumn(provider, collation));
            child.ForeignKeyConstraints.Add(
                new DmForeignKeyConstraint(
                    null,
                    "co_lines",
                    "fk_co",
                    [new DmOrderedColumn("code")],
                    "co_parents",
                    [new DmOrderedColumn("code")]
                )
            );
            return child;
        }

        await db.CreateTableIfNotExistsAsync(Child(strict));
        var result = await db.ReconcileTableAsync(Child(loose), updateCollations: true);
        if (provider is DbProviderType.SqlServer or DbProviderType.MySql)
        {
            Assert.Equal("code", Assert.Single(result.Blocked).Name);
            Assert.Equal(strict, await CoGetAsync(db));
        }
        else if (result.Blocked.Count == 0)
        {
            Assert.Equal(loose, await CoGetAsync(db));
        }

        Assert.Single((await db.GetTableAsync(null, "co_lines"))!.ForeignKeyConstraints);
        await db.DropTableIfExistsAsync(null, "co_lines");
        await db.DropTableIfExistsAsync(null, "co_parents");
    }

    [Fact]
    protected virtual async Task Collation_of_a_generated_column_Async()
    {
        using var db = await OpenConnectionAsync();
        var provider = db.GetDbProviderType();
        var (strict, loose) = await CoNamesAsync(db);
        await db.DropTableIfExistsAsync(null, "co_lines");
        var upper = CoColumn(provider, provider == DbProviderType.SqlServer ? null : strict, "code_upper");
        upper.IsNullable = true;
        upper.IsStored = true;
        upper.GeneratedExpression = "upper(code)";
        await db.CreateTableIfNotExistsAsync(CoTable(CoColumn(provider, null), upper));

        if (provider == DbProviderType.SqlServer)
        {
            // Its collation comes from the expression
            Assert.Null(await CoGetAsync(db, "code_upper"));
            var wrong = upper.Copy();
            wrong.SetCollation(provider, strict);
            await Assert.ThrowsAsync<ArgumentException>(() =>
                db.CreateTableIfNotExistsAsync(new DmTable(null, "co_wrong", [wrong]))
            );
        }
        else
        {
            Assert.Equal(strict, await CoGetAsync(db, "code_upper"));
            await AssertCreatesTheSameAgainAsync(db, null, "co_lines");
            Assert.True(await db.AlterColumnCollationIfExistsAsync(null, "co_lines", "code_upper", loose));
            Assert.Equal(loose, await CoGetAsync(db, "code_upper"));
        }

        await CoInsertAsync(db, "anna");
        Assert.Equal("ANNA", await db.ExecuteScalarAsync<string>("SELECT code_upper FROM co_lines"));

        // PostgreSQL and SQL Server do not change a column that a generated one uses
        var result = await db.ReconcileTableAsync(CoTable(CoColumn(provider, strict), upper), updateCollations: true);
        var isRefused = provider is DbProviderType.PostgreSql or DbProviderType.SqlServer;
        Assert.Equal(isRefused ? 1 : 0, result.Blocked.Count(b => b.Name == "code"));
        Assert.Equal(isRefused ? null : strict, await CoGetAsync(db));
        await db.DropTableIfExistsAsync(null, "co_lines");
    }

    [Fact]
    protected virtual async Task Collation_methods_check_their_input_Async()
    {
        using var db = await OpenConnectionAsync();
        var provider = db.GetDbProviderType();
        var (strict, _) = await CoNamesAsync(db);
        await db.DropTableIfExistsAsync(null, "co_items");
        await db.CreateTableIfNotExistsAsync<CoItem>();

        Assert.False(await db.AlterColumnCollationIfExistsAsync(null, "co_nothing", "code", strict));
        Assert.False(await db.AlterColumnCollationIfExistsAsync<CoItem>("nothing", strict));
        Assert.True(await db.AlterColumnCollationIfExistsAsync<CoItem>("label", strict));
        Assert.Equal(strict, await CoGetAsync(db, "label", "co_items"));
        Assert.True(await db.AlterColumnCollationIfExistsAsync(typeof(CoItem), "label", strict));
        await Assert.ThrowsAnyAsync<Exception>(() =>
            db.AlterColumnCollationIfExistsAsync<CoItem>("label", "x NOT NULL; DROP TABLE co_items")
        );
        await Assert.ThrowsAnyAsync<Exception>(() =>
            db.AlterColumnCollationIfExistsAsync<CoItem>("label", "\"x\" NOT NULL; DROP TABLE co_items; --\"")
        );
        Assert.True(await db.DoesTableExistAsync<CoItem>());
        Assert.Equal(strict, await CoGetAsync(db, "label", "co_items"));

        if (provider != DbProviderType.Sqlite)
        {
            // A number has no collation
            await Assert.ThrowsAnyAsync<DbException>(() => db.AlterColumnCollationIfExistsAsync<CoItem>("id", strict));
        }

        await db.DropTableIfExistsAsync(null, "co_items");
    }

    [Fact]
    protected virtual async Task Collation_with_a_schema_Async()
    {
        using var db = await OpenConnectionAsync();
        if (db.GetDbProviderType() != DbProviderType.PostgreSql)
        {
            // Only PostgreSQL has collations in schemas
            return;
        }

        await db.ExecuteAsync(
            """
            DROP TABLE IF EXISTS co_lines;
            DROP SCHEMA IF EXISTS co_other CASCADE;
            CREATE SCHEMA co_other;
            CREATE COLLATION co_other."My.One" FROM "C";
            CREATE COLLATION co_other."C" FROM "POSIX";
            """
        );
        const string dotted = "\"co_other\".\"My.One\"";
        const string shadowed = "\"co_other\".\"C\"";
        await db.CreateTableIfNotExistsAsync(CoTable(CoColumn(DbProviderType.PostgreSql, dotted)));
        Assert.Equal(dotted, await CoGetAsync(db));
        await AssertCreatesTheSameAgainAsync(db, null, "co_lines");

        // One name, two collations
        Assert.True(await db.AlterColumnCollationIfExistsAsync(null, "co_lines", "code", shadowed));
        Assert.Equal(shadowed, await CoGetAsync(db));
        var plan = await db.GetTableReconciliationPlanAsync(CoTable(CoColumn(DbProviderType.PostgreSql, "C")));
        Assert.Equal("code", Assert.Single(plan.Drift).Name);
        Assert.True(await db.AlterColumnCollationIfExistsAsync(null, "co_lines", "code", "C"));
        Assert.Equal("C", await CoGetAsync(db));
        plan = await db.GetTableReconciliationPlanAsync(
            CoTable(CoColumn(DbProviderType.PostgreSql, "\"pg_catalog\".\"C\""))
        );
        Assert.Empty(plan.Drift);
        await db.ExecuteAsync("DROP TABLE co_lines; DROP SCHEMA co_other CASCADE");
    }

    [Fact]
    protected virtual async Task Collation_that_sql_server_refuses_leaves_the_transaction_Async()
    {
        using var db = await OpenConnectionAsync();
        if (db.GetDbProviderType() != DbProviderType.SqlServer)
        {
            // Only SQL Server ends the transaction of the caller for some of its refusals
            return;
        }

        var (strict, loose) = await CoNamesAsync(db);
        string[] uses =
        [
            "CREATE STATISTICS st_co ON co_lines (code)",
            "ALTER TABLE co_lines ADD extra AS (upper(code))",
            "EXEC('CREATE VIEW dbo.v_co WITH SCHEMABINDING AS SELECT code FROM dbo.co_lines')",
            "CREATE TABLE co_uses (code nvarchar(20) COLLATE Latin1_General_BIN2 REFERENCES co_lines (code))",
            "ALTER TABLE co_lines WITH NOCHECK ADD CONSTRAINT ck_co CHECK (code <> 'x')",
        ];
        foreach (var use in uses)
        {
            await db.ExecuteAsync(
                "DROP VIEW IF EXISTS v_co; DROP TABLE IF EXISTS co_uses; DROP TABLE IF EXISTS co_lines"
            );
            var before = CoTable(CoColumn(DbProviderType.SqlServer, strict));
            before.UniqueConstraints.Add(
                new DmUniqueConstraint(null, "co_lines", "uc_co", [new DmOrderedColumn("code")])
            );
            before.Indexes.Add(
                new DmIndex(null, "co_lines", "ix_co", [new DmOrderedColumn("code")]) { Condition = "code > 'a'" }
            );
            await db.CreateTableIfNotExistsAsync(before);
            await CoInsertAsync(db, "anna");
            await db.ExecuteAsync(use);

            using (var tx = db.BeginTransaction())
            {
                var after = CoTable(CoColumn(DbProviderType.SqlServer, loose));
                after.UniqueConstraints.AddRange(before.UniqueConstraints);
                after.Indexes.AddRange(before.Indexes);
                var result = await db.ReconcileTableAsync(after, updateCollations: true, tx: tx);
                Assert.True(result.Blocked.Any(b => b.Name == "code"), $"{use}: {string.Join("; ", result.Blocked)}");
                await db.ExecuteAsync("INSERT INTO co_lines (id, code) VALUES (5, 'other')", transaction: tx);
                tx.Commit();
            }

            await Assert.ThrowsAnyAsync<DbException>(() =>
                db.AlterColumnCollationIfExistsAsync(null, "co_lines", "code", loose)
            );
            var read = (await db.GetTableAsync(null, "co_lines"))!;
            Assert.Equal(strict, read.Columns[1].GetCollation(DbProviderType.SqlServer));
            Assert.Single(read.UniqueConstraints);
            Assert.Equal(2, await db.ExecuteScalarAsync<int>("SELECT COUNT(*) FROM co_lines"));
        }

        await db.ExecuteAsync("DROP VIEW IF EXISTS v_co; DROP TABLE IF EXISTS co_uses; DROP TABLE IF EXISTS co_lines");
    }

    [Fact]
    protected virtual async Task Migrator_changes_a_collation_only_when_asked_Async()
    {
        using var db = await OpenConnectionAsync();
        var provider = db.GetDbProviderType();
        var (strict, loose) = await CoNamesAsync(db);
        await db.DropTableIfExistsAsync(null, "co_lines");
        await db.DropTableIfExistsAsync(null, "co_ledger");
        DmMigrator Migrator(string collation, bool update) =>
            new DmMigrator(
                new DmMigrationOptions { TableStateTableName = "co_ledger", UpdateCollations = update }
            ).AddTable(CoTable(CoColumn(provider, collation)));

        await Migrator(strict, false).MigrateAsync(db);
        var off = Assert.Single((await Migrator(loose, false).MigrateAsync(db)).Tables).Reconciliation!;
        Assert.Equal("code", Assert.Single(off.Drift).Name);
        Assert.Equal(strict, await CoGetAsync(db));

        var on = Assert.Single((await Migrator(loose, true).MigrateAsync(db, force: true)).Tables).Reconciliation!;
        Assert.Single(on.UpdatedCollations);
        Assert.Equal(loose, await CoGetAsync(db));

        // An instance of the version before does not put the old one back
        var old = Assert.Single((await Migrator(strict, true).MigrateAsync(db)).Tables);
        Assert.Equal(DmTableMigrationOutcome.Superseded, old.Outcome);
        Assert.Equal(loose, await CoGetAsync(db));
        await db.DropTableIfExistsAsync(null, "co_lines");
        await db.DropTableIfExistsAsync(null, "co_ledger");
    }
}

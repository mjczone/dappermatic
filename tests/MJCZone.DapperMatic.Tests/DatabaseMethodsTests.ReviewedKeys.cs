using Dapper;
using MJCZone.DapperMatic.Models;
using MJCZone.DapperMatic.Providers.MySql;
using MJCZone.DapperMatic.Providers.SqlServer;

namespace MJCZone.DapperMatic.Tests;

public abstract partial class DatabaseMethodsTests
{
    [Fact]
    protected virtual async Task An_auto_incremented_column_can_be_dropped_with_its_keys_Async()
    {
        using var db = await OpenConnectionAsync();
        if (db.GetDbProviderType() == DbProviderType.Sqlite)
        {
            // Only the primary key auto-increments there
            return;
        }

        await db.DropTableIfExistsAsync(null, "kr_items");
        await db.CreateTableIfNotExistsAsync(
            new DmTable(
                null,
                "kr_items",
                [
                    new DmColumn("code", typeof(int), isPrimaryKey: true),
                    new DmColumn("n", typeof(int), isAutoIncrement: true),
                    new DmColumn("m", typeof(int)),
                ],
                uniqueConstraints: [new DmUniqueConstraint("uq_kr", [new("n"), new("m")])],
                indexes: [new DmIndex("ix_kr", [new("n")])]
            )
        );
        await db.ExecuteAsync("INSERT INTO kr_items (code, m) VALUES (1, 7), (2, 7)");
        Assert.True(await db.DropColumnIfExistsAsync(null, "kr_items", "n"));
        var table = (await db.GetTableAsync(null, "kr_items"))!;
        Assert.Equal(["code", "m"], table.Columns.Select(c => c.ColumnName));
        Assert.Empty(table.UniqueConstraints);
        Assert.Empty(table.Indexes);
        Assert.False(await db.DropColumnIfExistsAsync(null, "kr_items", "n"));

        // Added again as a part of a key of two columns
        var model = new DmTable(
            null,
            "kr_rows",
            [new DmColumn("tenant", typeof(int)), new DmColumn("id", typeof(int), isAutoIncrement: true)],
            new DmPrimaryKeyConstraint("pk_kr_rows", [new("id"), new("tenant")])
        );
        await db.DropTableIfExistsAsync(null, "kr_rows");
        await db.CreateTableIfNotExistsAsync(new DmTable(null, "kr_rows", [new DmColumn("tenant", typeof(int))]));
        await db.ExecuteAsync("INSERT INTO kr_rows (tenant) VALUES (1), (1)");
        var result = await db.ReconcileTableAsync(model);
        Assert.Empty(result.Blocked);
        Assert.Equal(new[] { 1, 2 }, (await db.QueryAsync<int>("SELECT id FROM kr_rows ORDER BY id")).ToArray());
        await db.DropTableIfExistsAsync(null, "kr_rows");
        await db.DropTableIfExistsAsync(null, "kr_items");
    }

    [Fact]
    protected virtual async Task A_blocked_index_is_not_created_with_its_table_Async()
    {
        using var db = await OpenConnectionAsync();
        await db.DropTableIfExistsAsync(null, "kr_items");
        var model = new DmTable(
            null,
            "kr_items",
            [new DmColumn("id", typeof(int)), new DmColumn("mail", typeof(int), isNullable: true, isIndexed: true)],
            indexes: [new DmIndex("ux_kr", [new("mail")], isUnique: true) { Condition = "id > 1" }]
        );
        var result = await db.ReconcileTableAsync(model);
        Assert.True(result.TableCreated);
        var indexes = (await db.GetTableAsync(null, "kr_items"))!.Indexes;
        Assert.Equal(1, indexes.Count + result.Blocked.Count);
        Assert.True(model.Columns[1].IsIndexed);
        await db.DropTableIfExistsAsync(null, "kr_items");
    }

    [Fact]
    protected virtual async Task A_primary_key_added_later_is_nonclustered_if_the_model_says_so_Async()
    {
        using var db = await OpenConnectionAsync();
        if (db.GetDbProviderType() != DbProviderType.SqlServer)
        {
            return;
        }

        var columns = new[] { new DmColumn("id", typeof(int)), new DmColumn("day", typeof(int)) };
        async Task CheckAsync(DmTable model)
        {
            await db.DropTableIfExistsAsync(null, "kr_items");
            await db.CreateTableIfNotExistsAsync(new DmTable(null, "kr_items", columns));
            model.PrimaryKeyConstraint = new DmPrimaryKeyConstraint("pk_kr", [new("id")]);
            Assert.Empty((await db.ReconcileTableAsync(model)).Blocked);
            Assert.Equal(
                "NONCLUSTERED",
                await db.ExecuteScalarAsync<string>("SELECT type_desc FROM sys.indexes WHERE name = 'pk_kr'")
            );
            Assert.False((await db.GetTableReconciliationPlanAsync(model)).HasDrift);
        }

        await CheckAsync(
            new DmTable(null, "kr_items", columns)
            {
                Indexes = [new DmSqlServerIndex("ix_kr", [new("day")]) { IsClustered = true }],
            }
        );
        await CheckAsync(
            new DmTable(null, "kr_items", columns) { ProviderElements = [new DmSqlServerNonclusteredPrimaryKey()] }
        );
        await db.DropTableIfExistsAsync(null, "kr_items");
    }

    [Fact]
    protected virtual async Task A_unique_index_with_an_expression_is_not_a_constraint_Async()
    {
        using var db = await OpenConnectionAsync();
        var isMySql = db.GetDbProviderType() == DbProviderType.MySql;
        if (isMySql && (await db.ExecuteScalarAsync<string>("SELECT VERSION()"))!.StartsWith("8.") is false)
        {
            return;
        }

        if (db.GetDbProviderType() == DbProviderType.SqlServer)
        {
            return;
        }

        await db.DropTableIfExistsAsync(null, "kr_items");
        var model = new DmTable(
            null,
            "kr_items",
            [new DmColumn("tenant", typeof(int)), new DmColumn("mail", typeof(string), length: 50)],
            indexes:
            [
                new DmIndex("ux_kr", [new("tenant"), DmOrderedColumn.FromExpression("lower(mail)")], isUnique: true),
            ]
        );
        await db.CreateTableIfNotExistsAsync(model);
        var table = (await db.GetTableAsync(null, "kr_items"))!;
        Assert.Empty(table.UniqueConstraints);
        Assert.Single(table.Indexes);
        await AssertCreatesTheSameAgainAsync(db, null, "kr_items");

        // Also on a connection that DapperMatic has to open, where MySQL loses temporary tables between statements
        db.Close();
        for (var i = 0; i < 2; i++)
        {
            var result = await db.ReconcileTableAsync(model, replaceIndexes: true);
            Assert.False(result.Changed);
            Assert.Empty(result.Drift);
        }

        db.Open();
        await db.DropTableIfExistsAsync(null, "kr_items");
    }

    [Fact]
    protected virtual async Task Postgresql_indexes_keep_what_a_model_cannot_say_Async()
    {
        using var db = await OpenConnectionAsync();
        if (db.GetDbProviderType() != DbProviderType.PostgreSql)
        {
            return;
        }

        await db.DropTableIfExistsAsync(null, "kr_items");
        await db.ExecuteAsync("CREATE TABLE kr_items (id int NOT NULL, x int, mail text COLLATE \"C\" NOT NULL)");
        await db.ExecuteAsync("CREATE UNIQUE INDEX ux_kr ON kr_items (id)");
        await db.ExecuteAsync("ALTER TABLE kr_items REPLICA IDENTITY USING INDEX ux_kr");
        await db.ExecuteAsync("CREATE INDEX ix_kr ON kr_items (lower(mail))");
        await db.ExecuteAsync("CREATE INDEX ix_kr_own ON kr_items (lower(mail) COLLATE \"POSIX\")");
        var model = new DmTable(
            null,
            "kr_items",
            [
                new DmColumn("id", typeof(int)),
                new DmColumn("x", typeof(int), isNullable: true),
                new DmColumn("mail", typeof(string)),
            ],
            indexes:
            [
                new DmIndex("ux_kr", [new("id")], isUnique: true) { IncludedColumns = ["x"] },
                new DmIndex("ix_kr", [DmOrderedColumn.FromExpression("lower(mail)")]),
                new DmPostgreSqlIndex("ix_kr_own", [DmOrderedColumn.FromExpression("lower(mail)")])
                {
                    Collations = ["POSIX"],
                },
            ]
        );
        var result = await db.ReconcileTableAsync(model, replaceIndexes: true);
        Assert.Equal("ux_kr", Assert.Single(result.Drift).Name);
        Assert.Empty(result.ReplacedIndexes);
        Assert.True(
            await db.ExecuteScalarAsync<bool>(
                "SELECT indisreplident FROM pg_index WHERE indexrelid = 'ux_kr'::regclass"
            )
        );
        await db.DropTableIfExistsAsync(null, "kr_items");
    }
}

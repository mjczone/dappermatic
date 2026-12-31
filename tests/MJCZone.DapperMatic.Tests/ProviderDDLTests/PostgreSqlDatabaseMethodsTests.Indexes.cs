using Dapper;
using MJCZone.DapperMatic.DataAnnotations;
using MJCZone.DapperMatic.Migrations;
using MJCZone.DapperMatic.Models;
using Npgsql;

namespace MJCZone.DapperMatic.Tests.ProviderDDLTests;

public abstract partial class PostgreSqlDatabaseMethodsTests<TDatabaseFixture>
{
    private static DmTable IndexModel(string tableName, params DmIndex[] indexes) =>
        new(
            null,
            tableName,
            [
                new DmColumn("id", typeof(int), isNullable: false, isPrimaryKey: true),
                new DmColumn("data", typeof(string), new() { [DbProviderType.PostgreSql] = "jsonb" }, isNullable: true),
                new DmColumn("name", typeof(string), length: 100, isNullable: true),
                new DmColumn("code", typeof(int), isNullable: true),
            ],
            indexes: indexes
        );

    private static DmIndex[] EveryFeature() =>
        [
            new DmPostgreSqlIndex("ixp_gin", [new("data")], method: "gin") { OperatorClasses = ["jsonb_path_ops"] },
            new DmPostgreSqlIndex("ixp_trgm", [new("lower(name)")], method: "GIN") { OperatorClasses = ["gin_trgm_ops"] },
            new DmPostgreSqlIndex("ixp_gist", [new("name")], method: "gist") { OperatorClasses = ["gist_trgm_ops(siglen=32)"] },
            new DmPostgreSqlIndex("ixp_brin", [new("id")], method: "brin") { Options = ["pages_per_range = 32", "autosummarize=true"] },
            new DmPostgreSqlIndex("ixp_hash", [new("name")], method: "hash"),
            new DmPostgreSqlIndex(
                "ixp_keys",
                [new("code"), new("name", DmColumnOrder.Descending), new("id")]
            )
            {
                OperatorClasses = [null, "varchar_pattern_ops"],
                Collations = ["", "C"],
                NullsOrders = [DmPostgreSqlNullsOrder.First, DmPostgreSqlNullsOrder.Last],
                IncludedColumns = ["data"],
                Options = ["fillfactor=70"],
                Condition = "code > 0",
            },
            new DmPostgreSqlIndex("ixp_nulls", [new("code"), new("name")], isUnique: true) { NullsNotDistinct = true },
            // All of this is what PostgreSQL does anyway
            new DmPostgreSqlIndex("ixp_defaults", [new("code"), new("name", DmColumnOrder.Descending)], method: "btree")
            {
                OperatorClasses = ["int4_ops", "text_ops"],
                NullsOrders = [DmPostgreSqlNullsOrder.Last, DmPostgreSqlNullsOrder.First],
            },
            new DmIndex("ixp_plain", [new("name")]),
        ];

    [Fact]
    public async Task Index_features_survive_a_round_trip_Async()
    {
        using var db = await OpenConnectionAsync();
        await db.ExecuteAsync("CREATE EXTENSION IF NOT EXISTS pg_trgm");
        await db.DropTableIfExistsAsync(null, "ixp_t");
        await db.DropTableIfExistsAsync(null, "ixp_copy");

        // From the model to the database, and the model is what is there
        var model = IndexModel("ixp_t", EveryFeature());
        Assert.True(await db.CreateTableIfNotExistsAsync(model));
        var plan = await db.GetTableReconciliationPlanAsync(model, replaceIndexes: true);
        Assert.False(plan.HasChanges, string.Join("; ", plan.IndexReplacements));
        Assert.Empty(plan.Drift);

        // From the database to a model
        var stored = await db.GetTableAsync(null, "ixp_t");
        Assert.All(stored!.Indexes, i => Assert.Null(i.OtherFeatures));
        DmPostgreSqlIndex Read(string name) => Assert.IsType<DmPostgreSqlIndex>(stored.Indexes.Single(i => i.IndexName == name));
        Assert.Equal(("gin", "jsonb_path_ops"), (Read("ixp_gin").Method, Assert.Single(Read("ixp_gin").OperatorClasses)));
        Assert.Equal("lower((name)::text)", Read("ixp_trgm").Columns[0].Expression);
        Assert.Equal("gist_trgm_ops(siglen=32)", Assert.Single(Read("ixp_gist").OperatorClasses));
        Assert.Equal(["pages_per_range=32", "autosummarize=true"], Read("ixp_brin").Options);
        Assert.Equal("hash", Read("ixp_hash").Method);
        Assert.True(Read("ixp_nulls").NullsNotDistinct);
        var keys = Read("ixp_keys");
        Assert.Null(keys.Method);
        Assert.Equal([null, "varchar_pattern_ops", null], keys.OperatorClasses);
        Assert.Equal([null, "C", null], keys.Collations);
        Assert.Equal(
            [DmPostgreSqlNullsOrder.First, DmPostgreSqlNullsOrder.Last, DmPostgreSqlNullsOrder.Default],
            keys.NullsOrders
        );
        Assert.Equal(["data"], keys.IncludedColumns);
        Assert.Equal(["fillfactor=70"], keys.Options);
        foreach (var name in new[] { "ixp_defaults", "ixp_plain" })
        {
            Assert.IsType<DmIndex>(stored.Indexes.Single(i => i.IndexName == name));
        }

        // And from that model to a new table, which has the same indexes to the letter
        var copy = new DmTable(null, "ixp_copy", [.. stored.Columns], indexes:
            [.. stored.Indexes.Select(i =>
            {
                i.IndexName = i.IndexName.Replace("ixp_", "ixc_");
                i.TableName = "ixp_copy";
                return i;
            })]);
        foreach (var column in copy.Columns)
        {
            (column.TableName, column.IsPrimaryKey) = ("ixp_copy", false);
        }

        Assert.True(await db.CreateTableIfNotExistsAsync(copy));
        async Task<List<string>> DefinitionsAsync(string table) =>
            [.. await db.QueryAsync<string>(
                "SELECT replace(replace(indexdef, 'ixc_', 'ixp_'), 'ixp_copy', 'ixp_t') FROM pg_indexes WHERE tablename = @table AND indexname NOT LIKE 'pk%' ORDER BY 1",
                new { table })];
        Assert.Equal(await DefinitionsAsync("ixp_t"), await DefinitionsAsync("ixp_copy"));

        await db.DropTableIfExistsAsync(null, "ixp_t");
        await db.DropTableIfExistsAsync(null, "ixp_copy");
    }

    [Fact]
    public async Task Changed_index_features_replace_the_index_Async()
    {
        using var db = await OpenConnectionAsync();
        await db.DropTableIfExistsAsync(null, "ixp_change");
        DmTable Model(params DmIndex[] indexes) => IndexModel("ixp_change", indexes);
        await db.CreateTableIfNotExistsAsync(Model(new DmIndex("ixp_c", [new("name")])));

        DmPostgreSqlIndex[] steps =
        [
            new("ixp_c", [new("name")]) { Options = ["fillfactor=70"] },
            new("ixp_c", [new("name")]) { Options = ["fillfactor=80"] },
            new("ixp_c", [new("name")]) { Collations = ["C"] },
            new("ixp_c", [new("name")]) { NullsOrders = [DmPostgreSqlNullsOrder.First] },
            new("ixp_c", [new("name")]) { OperatorClasses = ["varchar_pattern_ops"] },
            new("ixp_c", [new("name")], method: "hash"),
            new("ixp_c", [new("name")], isUnique: true),
            new("ixp_c", [new("name")], isUnique: true) { NullsNotDistinct = true },
            new("ixp_c", [new("name")]),
        ];
        foreach (var step in steps)
        {
            var drift = await db.ReconcileTableAsync(Model(step));
            Assert.Single(drift.Drift);
            Assert.Empty(drift.ReplacedIndexes);
            var result = await db.ReconcileTableAsync(Model(step), replaceIndexes: true);
            Assert.Single(result.ReplacedIndexes);
            Assert.Equal(step.GetFeatures(), (await db.GetIndexAsync(null, "ixp_change", "ixp_c"))!.GetFeatures());
            Assert.False((await db.ReconcileTableAsync(Model(step), replaceIndexes: true)).Changed);
        }

        // A model for every database says nothing about these, so what somebody set by hand stays
        await db.ExecuteAsync("ALTER INDEX ixp_c SET (fillfactor = 50)");
        var kept = await db.ReconcileTableAsync(Model(new DmIndex("ixp_c", [new("name")])), replaceIndexes: true);
        Assert.Empty(kept.ReplacedIndexes);
        Assert.Contains("fillfactor=50", Assert.Single(kept.Drift).Description, StringComparison.Ordinal);

        // An ordinary index on the same column does not do the job of another kind of index
        var hash = Model(new DmIndex("ixp_c", [new("name")]), new DmPostgreSqlIndex("ixp_h", [new("name")], method: "hash"));
        Assert.Single((await db.ReconcileTableAsync(hash)).Applied);
        await db.DropIndexIfExistsAsync(null, "ixp_change", "ixp_h");

        // A renamed column is in an index with these too
        var renamed = Model(new DmPostgreSqlIndex("ixp_c", [new("title")]) { OperatorClasses = ["text_ops"], Options = ["fillfactor=50"] });
        renamed.Columns[2] = new DmColumn("title", typeof(string), length: 100, isNullable: true) { PreviousNames = ["name"] };
        var afterRename = await db.ReconcileTableAsync(renamed, replaceIndexes: true);
        Assert.Single(afterRename.Renamed);
        Assert.Empty(afterRename.ReplacedIndexes);

        await db.DropTableIfExistsAsync(null, "ixp_change");
    }

    [Fact]
    public async Task What_a_postgresql_index_cannot_describe_is_not_replaced_Async()
    {
        using var db = await OpenConnectionAsync();
        await db.DropTableIfExistsAsync(null, "ixp_other");
        await db.CreateTableIfNotExistsAsync(IndexModel("ixp_other"));
        await db.ExecuteAsync(
            """
            DROP SCHEMA IF EXISTS ixp_schema CASCADE;
            CREATE SCHEMA ixp_schema;
            CREATE COLLATION ixp_schema.own (locale = 'C');
            CREATE INDEX ixp_o ON ixp_other (name COLLATE ixp_schema.own)
            """
        );
        Assert.Contains("collation", (await db.GetIndexAsync(null, "ixp_other", "ixp_o"))!.OtherFeatures, StringComparison.Ordinal);
        var result = await db.ReconcileTableAsync(
            IndexModel("ixp_other", new DmPostgreSqlIndex("ixp_o", [new("code")])),
            replaceIndexes: true
        );
        Assert.Empty(result.ReplacedIndexes);
        Assert.Single(result.Drift);
        await db.ExecuteAsync("DROP SCHEMA ixp_schema CASCADE");
        await db.DropTableIfExistsAsync(null, "ixp_other");
    }

    [Fact]
    public async Task Indexes_can_be_built_concurrently_Async()
    {
        using var db = await OpenConnectionAsync();
        await db.DropTableIfExistsAsync(null, "ixp_concurrent");
        await db.CreateTableIfNotExistsAsync(IndexModel("ixp_concurrent"));
        await db.ExecuteAsync("INSERT INTO ixp_concurrent (id, code) VALUES (1, 5), (2, 5)");
        var pg = db.PostgreSql();

        // A build that fails leaves nothing behind
        var unique = new DmIndex(null, "ixp_concurrent", "ixp_cc", [new("code")], isUnique: true);
        await Assert.ThrowsAsync<PostgresException>(() => pg.CreateIndexIfNotExistsAsync(unique, isConcurrent: true));
        Assert.False(await db.DoesIndexExistAsync(null, "ixp_concurrent", "ixp_cc"));

        // What a build left that was stopped halfway is built again
        await Assert.ThrowsAsync<PostgresException>(
            () => db.ExecuteAsync("CREATE UNIQUE INDEX CONCURRENTLY ixp_cc ON ixp_concurrent (code)")
        );
        Assert.True(await db.DoesIndexExistAsync(null, "ixp_concurrent", "ixp_cc"));
        await db.ExecuteAsync("DELETE FROM ixp_concurrent WHERE id = 2");
        Assert.True(await pg.CreateIndexIfNotExistsAsync(unique, isConcurrent: true));
        Assert.Null((await db.GetIndexAsync(null, "ixp_concurrent", "ixp_cc"))!.OtherFeatures);
        Assert.False(await pg.CreateIndexIfNotExistsAsync(unique, isConcurrent: true));

        Assert.True(
            await pg.CreateIndexIfNotExistsAsync<ConcurrentDoc>(
                new DmPostgreSqlIndex("ixp_cg", [new("data")], method: "gin"),
                isConcurrent: true
            )
        );
        Assert.Equal("gin", Assert.IsType<DmPostgreSqlIndex>(await db.GetIndexAsync(null, "ixp_concurrent", "ixp_cg")).Method);
        using (var tx = db.BeginTransaction())
        {
            await Assert.ThrowsAsync<ArgumentException>(
                () => pg.CreateIndexIfNotExistsAsync(unique, isConcurrent: true, tx)
            );
        }

        await db.DropTableIfExistsAsync(null, "ixp_concurrent");
    }

    [Fact]
    public async Task Invalid_index_features_are_refused_Async()
    {
        using var db = await OpenConnectionAsync();
        await db.DropTableIfExistsAsync(null, "ixp_refuse");
        await db.CreateTableIfNotExistsAsync(IndexModel("ixp_refuse"));
        DmPostgreSqlIndex[] refused =
        [
            new(null, "ixp_refuse", "ixp_r", [new("name")], method: "gin (name); DROP TABLE x"),
            new(null, "ixp_refuse", "ixp_r", [new("name")]) { OperatorClasses = ["text_ops); --"] },
            new(null, "ixp_refuse", "ixp_r", [new("name")]) { Options = ["fillfactor=70) WHERE (true"] },
            new(null, "ixp_refuse", "ixp_r", [new("name")]) { Collations = ["C", "C"] },
        ];
        foreach (var index in refused)
        {
            await Assert.ThrowsAsync<ArgumentException>(() => db.CreateIndexIfNotExistsAsync(index));
        }

        await db.DropTableIfExistsAsync(null, "ixp_refuse");
    }

    [DmTable(tableName: "ixp_concurrent")]
    private sealed class ConcurrentDoc
    {
        [DmColumn("id")]
        public int Id { get; set; }
    }
}

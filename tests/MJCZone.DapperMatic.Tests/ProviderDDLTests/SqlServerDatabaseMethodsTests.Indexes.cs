using Dapper;
using MJCZone.DapperMatic.DataAnnotations;
using MJCZone.DapperMatic.Models;

namespace MJCZone.DapperMatic.Tests.ProviderDDLTests;

public abstract partial class SqlServerDatabaseMethodsTests<TDatabaseFixture>
{
    private static DmTable IndexModel(string tableName, params DmIndex[] indexes) =>
        new(
            null,
            tableName,
            [
                new DmColumn("id", typeof(int), isNullable: false, isPrimaryKey: true),
                new DmColumn("name", typeof(string), length: 100, isNullable: true),
                new DmColumn("code", typeof(int), isNullable: true),
                new DmColumn("amount", typeof(decimal), precision: 10, scale: 2, isNullable: true),
            ],
            indexes: indexes
        );

    // Every kind of index, and its type, compression and order as SQL Server has them
    private const string IndexDefinitions = """
        SELECT CONCAT(REPLACE(i.name, 'ixsc_', 'ixs_'), '|', i.type_desc COLLATE DATABASE_DEFAULT, '|', i.is_unique, '|', i.is_primary_key, '|', i.fill_factor, '|',
            i.ignore_dup_key, '|', i.filter_definition, '|',
            (SELECT MAX(p.data_compression_desc COLLATE DATABASE_DEFAULT) FROM sys.partitions p WHERE p.object_id = i.object_id AND p.index_id = i.index_id), '|',
            (SELECT STRING_AGG(CONCAT(COL_NAME(c.object_id, c.column_id), ' ', c.key_ordinal, c.is_descending_key, c.is_included_column), ',')
                WITHIN GROUP (ORDER BY c.index_column_id)
                FROM sys.index_columns c WHERE c.object_id = i.object_id AND c.index_id = i.index_id))
        FROM sys.indexes i WHERE i.object_id = OBJECT_ID(@table) AND i.is_primary_key = 0
        UNION ALL SELECT i.type_desc COLLATE DATABASE_DEFAULT FROM sys.indexes i WHERE i.object_id = OBJECT_ID(@table) AND i.is_primary_key = 1
        ORDER BY 1
        """;

    [Fact]
    public async Task Index_features_survive_a_round_trip_Async()
    {
        using var db = await OpenConnectionAsync();
        var isOrdered = await db.GetDatabaseVersionAsync() >= new Version(16, 0);
        DmIndex[][] models =
        [
            [
                new DmSqlServerIndex("ixs_clustered", [new("code"), new("name", DmColumnOrder.Descending)], isClustered: true) { FillFactor = 70 },
                new DmSqlServerIndex("ixs_unique", [new("code"), new("id")], isUnique: true) { IgnoreDuplicateKeys = true, Compression = DmSqlServerCompression.Row },
                new DmSqlServerIndex("ixs_page", [new("name")])
                {
                    Compression = DmSqlServerCompression.Page,
                    IncludedColumns = ["code"],
                    Condition = "code > 0",
                },
                new DmSqlServerIndex("ixs_columns", [new("code"), new("amount")], isColumnstore: true)
                {
                    Compression = DmSqlServerCompression.ColumnstoreArchive,
                    Condition = "code > 0",
                },
                // All of this is what SQL Server does anyway
                new DmSqlServerIndex("ixs_defaults", [new("amount")]) { FillFactor = 100 },
                new DmIndex("ixs_plain", [new("name")]),
            ],
            [new DmSqlServerIndex("ixs_table", [], isClustered: true, isColumnstore: true)],
            [new DmSqlServerIndex("ixs_ordered", [new("code")], isClustered: true, isColumnstore: true)],
        ];
        foreach (var indexes in models)
        {
            await db.DropTableIfExistsAsync(null, "ixs_t");
            await db.DropTableIfExistsAsync(null, "ixs_copy");

            // From the model to the database, and the model is what is there
            var model = IndexModel("ixs_t", indexes);
            Assert.True(await db.CreateTableIfNotExistsAsync(model));
            var plan = await db.GetTableReconciliationPlanAsync(model, replaceIndexes: true);
            Assert.False(plan.HasChanges, string.Join("; ", plan.IndexReplacements));
            Assert.Empty(plan.Drift);
            Assert.Equal(indexes[0].IndexName == "ixs_ordered" && !isOrdered ? 1 : 0, plan.ReducedIndexes.Count);

            // From the database to a model
            var stored = await db.GetTableAsync(null, "ixs_t");
            Assert.Equal(indexes.Length, stored!.Indexes.Count);
            Assert.All(stored.Indexes, i => Assert.Null(i.OtherFeatures));
            foreach (var index in indexes)
            {
                var read = stored.Indexes.Single(i => i.IndexName == index.IndexName);
                Assert.Equal(index.GetFeatures(), read.GetFeatures());
                Assert.Equal(index.GetFeatures().Any() ? typeof(DmSqlServerIndex) : typeof(DmIndex), read.GetType());
                Assert.Equal(index.IncludedColumns, read.IncludedColumns);
                Assert.Equal(index.IndexName == "ixs_ordered" && !isOrdered ? 0 : index.Columns.Count, read.Columns.Count);
            }

            // And from that model to a new table, which has the same indexes and the same kind of primary key
            foreach (var index in stored.Indexes)
            {
                index.IndexName = index.IndexName.Replace("ixs_", "ixsc_");
                index.TableName = "ixs_copy";
            }

            var copy = new DmTable(null, "ixs_copy", [.. stored.Columns], indexes: [.. stored.Indexes]);
            Assert.True(await db.CreateTableIfNotExistsAsync(copy));
            var expected = (await db.QueryAsync<string>(IndexDefinitions, new { table = "ixs_t" })).ToList();
            Assert.Contains("NONCLUSTERED", expected);
            Assert.Equal(expected, await db.QueryAsync<string>(IndexDefinitions, new { table = "ixs_copy" }));
        }

        await db.DropTableIfExistsAsync(null, "ixs_t");
        await db.DropTableIfExistsAsync(null, "ixs_copy");
    }

    [Fact]
    public async Task Changed_index_features_replace_the_index_Async()
    {
        using var db = await OpenConnectionAsync();
        await db.DropTableIfExistsAsync(null, "ixs_change");
        DmTable Model(params DmIndex[] indexes) => IndexModel("ixs_change", indexes);

        // The table has a nonclustered primary key, so that its index can be clustered
        await db.CreateTableIfNotExistsAsync(Model(new DmSqlServerIndex("ixs_c", [new("name")], isClustered: true)));

        DmSqlServerIndex[] steps =
        [
            new("ixs_c", [new("name")], isClustered: true) { FillFactor = 60 },
            new("ixs_c", [new("name")]) { FillFactor = 60 },
            new("ixs_c", [new("name")]) { FillFactor = 80 },
            new("ixs_c", [new("name")]) { Compression = DmSqlServerCompression.Page },
            new("ixs_c", [new("name")], isColumnstore: true),
            new("ixs_c", [], isClustered: true, isColumnstore: true),
            new("ixs_c", [], isClustered: true, isColumnstore: true) { Compression = DmSqlServerCompression.ColumnstoreArchive },
            new("ixs_c", [new("name")], isUnique: true) { IgnoreDuplicateKeys = true },
            new("ixs_c", [new("name")], isUnique: true, isClustered: true),
            new("ixs_c", [new("name")]),
        ];
        foreach (var step in steps)
        {
            // The primary key stays nonclustered when the clustered index is gone, which is reported too
            var drift = (await db.ReconcileTableAsync(Model(step))).Drift;
            Assert.Single(drift, d => d.ElementType == DmSchemaElementType.Index);
            Assert.All(drift, d => Assert.Contains(d.Name, (string[])["ixs_c", "primary key"]));
            using (var tx = db.BeginTransaction())
            {
                var result = await db.ReconcileTableAsync(Model(step), replaceIndexes: true, tx: tx);
                Assert.True(result.ReplacedIndexes.Count == 1, $"{step}: {string.Join("; ", result.Blocked)}");
                tx.Commit();
            }

            Assert.Equal(step.GetFeatures(), (await db.GetIndexAsync(null, "ixs_change", "ixs_c"))!.GetFeatures());
            Assert.False((await db.ReconcileTableAsync(Model(step), replaceIndexes: true)).Changed);
        }

        // Dropping a column leaves an index alone that has every column
        await db.ReconcileTableAsync(Model(steps[5]), replaceIndexes: true);
        Assert.True(await db.DropColumnIfExistsAsync(null, "ixs_change", "amount"));
        Assert.True(await db.DoesIndexExistAsync(null, "ixs_change", "ixs_c"));
        await db.DropTableIfExistsAsync(null, "ixs_change");
    }

    [Fact]
    public async Task A_second_clustered_index_is_blocked_Async()
    {
        using var db = await OpenConnectionAsync();
        await db.DropTableIfExistsAsync(null, "ixs_second");
        await db.CreateTableIfNotExistsAsync(IndexModel("ixs_second"));
        using (var tx = db.BeginTransaction())
        {
            var result = await db.ReconcileTableAsync(
                IndexModel(
                    "ixs_second",
                    new DmSqlServerIndex("ixs_s", [new("name")], isClustered: true),
                    new DmIndex("ixs_other", [new("code")])
                ),
                tx: tx
            );
            var blocked = Assert.Single(result.Blocked);
            Assert.Equal("ixs_s", blocked.Name);
            Assert.False(blocked.Unsupported);
            Assert.Contains("clustered", blocked.Note, StringComparison.Ordinal);
            Assert.Equal("ixs_other", Assert.Single(result.Applied).Name);
            tx.Commit();
        }

        await db.DropTableIfExistsAsync(null, "ixs_second");
    }

    [Fact]
    public async Task What_a_sql_server_index_cannot_describe_is_not_replaced_Async()
    {
        using var db = await OpenConnectionAsync();
        await db.DropTableIfExistsAsync(null, "ixs_other");
        await db.CreateTableIfNotExistsAsync(IndexModel("ixs_other"));
        foreach (var option in new[] { "FILLFACTOR = 50, PAD_INDEX = ON", "ALLOW_PAGE_LOCKS = OFF" })
        {
            await db.ExecuteAsync($"CREATE INDEX ixs_o ON ixs_other (name) WITH ({option})");
            var result = await db.ReconcileTableAsync(
                IndexModel("ixs_other", new DmSqlServerIndex("ixs_o", [new("code")])),
                replaceIndexes: true
            );
            Assert.Empty(result.ReplacedIndexes);
            Assert.Contains("cannot describe", Assert.Single(result.Drift).Description, StringComparison.Ordinal);
            await db.ExecuteAsync("DROP INDEX ixs_o ON ixs_other");
        }

        await db.DropTableIfExistsAsync(null, "ixs_other");
    }

    [Fact]
    public async Task Invalid_index_features_are_refused_Async()
    {
        using var db = await OpenConnectionAsync();
        await db.DropTableIfExistsAsync(null, "ixs_refuse");
        await db.CreateTableIfNotExistsAsync(IndexModel("ixs_refuse"));
        DmSqlServerIndex[] refused =
        [
            new(null, "ixs_refuse", "ixs_r", []),
            new(null, "ixs_refuse", "ixs_r", [new("name")]) { FillFactor = 101 },
            new(null, "ixs_refuse", "ixs_r", [new("name")]) { IgnoreDuplicateKeys = true },
            new(null, "ixs_refuse", "ixs_r", [new("name")], isClustered: true) { IncludedColumns = ["code"] },
            new(null, "ixs_refuse", "ixs_r", [new("name")], isUnique: true, isColumnstore: true),
        ];
        foreach (var index in refused)
        {
            await Assert.ThrowsAsync<ArgumentException>(() => db.CreateIndexIfNotExistsAsync(index));
        }

        await db.DropTableIfExistsAsync(null, "ixs_refuse");
    }

    [Fact]
    public async Task A_clustered_columnstore_index_can_be_declared_without_columns_Async()
    {
        using var db = await OpenConnectionAsync();
        await db.DropTableIfExistsAsync(null, "ixs_facts");
        await db.CreateTableIfNotExistsAsync<ColumnstoreFact>();
        var index = Assert.IsType<DmSqlServerIndex>(Assert.Single((await db.GetTableAsync(null, "ixs_facts"))!.Indexes));
        Assert.True(index is { IsClustered: true, IsColumnstore: true, IndexName: "ixs_facts_cci" });
        Assert.False((await db.ReconcileTableAsync<ColumnstoreFact>(replaceIndexes: true)).Changed);
        await db.DropTableIfExistsAsync(null, "ixs_facts");
    }

    [DmTable(tableName: "ixs_facts")]
    [DmSqlServerIndex(indexName: "ixs_facts_cci", IsClustered = true, IsColumnstore = true)]
    private sealed class ColumnstoreFact
    {
        [DmColumn("id", isPrimaryKey: true)]
        public int Id { get; set; }

        [DmColumn("amount")]
        public decimal Amount { get; set; }
    }
}

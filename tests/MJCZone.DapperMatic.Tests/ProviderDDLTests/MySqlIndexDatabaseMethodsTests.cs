using System.Data;
using System.Text.RegularExpressions;
using Dapper;
using MJCZone.DapperMatic.Models;
using Xunit.Abstractions;

namespace MJCZone.DapperMatic.Tests.ProviderDDLTests;

/// <summary>
/// The indexes that only MySQL and MariaDB have. Both run these tests.
/// </summary>
public abstract class MySqlIndexDatabaseMethodsTests(ITestOutputHelper output) : FilteredViewDatabaseMethodsTests(output)
{
    private static DmTable IndexModel(string tableName, bool hasVectors, params DmIndex[] indexes) =>
        new(
            null,
            tableName,
            [
                new DmColumn("id", typeof(int), isNullable: false, isPrimaryKey: true),
                new DmColumn("name", typeof(string), length: 100, isNullable: true),
                new DmColumn("body", typeof(string), new() { [DbProviderType.MySql] = "longtext" }, isNullable: true),
                new DmColumn("place", typeof(object), new() { [DbProviderType.MySql] = "point" }, isNullable: false),
                .. hasVectors
                    ? new[] { new DmColumn("embedding", typeof(object), new() { [DbProviderType.MySql] = "vector(3)" }, isNullable: false) }
                    : [],
            ],
            indexes: indexes
        );

    [Fact]
    public async Task Index_features_survive_a_round_trip_Async()
    {
        using var db = await OpenConnectionAsync();
        var (isMariaDb, canHide, hasVectors) = await GetServerAsync(db);
        await db.DropTableIfExistsAsync(null, "ixm_t");
        await db.DropTableIfExistsAsync(null, "ixm_copy");
        List<DmIndex> indexes =
        [
            new DmMySqlIndex("ixm_text", [new("name"), new("body")], indexType: DmMySqlIndexType.FullText),
            new DmMySqlIndex("ixm_prefix", [new("name"), new("body"), new("id")]) { PrefixLengths = [10, 20] },
            new DmMySqlIndex("ixm_unique", [new("body")], isUnique: true) { PrefixLengths = [30] },
            new DmMySqlIndex("ixm_spatial", [new("place")], indexType: DmMySqlIndexType.Spatial),
            new DmMySqlIndex("ixm_hidden", [new("name")]) { IsInvisible = true },
            // This is what the database does anyway
            new DmMySqlIndex("ixm_whole", [new("name"), new("id")]) { PrefixLengths = [100] },
            new DmIndex("ixm_plain", [new("name"), new("id")]),
        ];
        if (!isMariaDb)
        {
            indexes.Add(new DmMySqlIndex("ixm_ngram", [new("body")], indexType: DmMySqlIndexType.FullText) { Parser = "ngram" });
        }

        // Only some of the versions have vectors. The others say so.
        var vector = new DmMySqlIndex("ixm_vector", [new("embedding")], indexType: DmMySqlIndexType.Vector)
        {
            Options = ["M=8", "DISTANCE=cosine"],
        };
        var model = IndexModel("ixm_t", hasVectors, hasVectors ? [.. indexes, vector] : [.. indexes]);

        // From the model to the database, and the model is what is there
        Assert.True(await db.CreateTableIfNotExistsAsync(model));
        var plan = await db.GetTableReconciliationPlanAsync(model, replaceIndexes: true);
        Assert.False(plan.HasChanges, string.Join("; ", plan.IndexReplacements));
        Assert.Empty(plan.Drift);
        Assert.Equal(canHide ? 0 : 1, plan.ReducedIndexes.Count);

        // From the database to a model
        var stored = await db.GetTableAsync(null, "ixm_t");
        Assert.All(stored!.Indexes, i => Assert.Null(i.OtherFeatures));
        Assert.All(stored.Columns, c => Assert.False(c.IsUnique));
        foreach (var index in model.Indexes)
        {
            var read = stored.Indexes.Single(i => i.IndexName == index.IndexName);
            var isPlain = index.IndexName is "ixm_whole" or "ixm_plain" || (index.IndexName == "ixm_hidden" && !canHide);
            Assert.Equal(isPlain ? typeof(DmIndex) : typeof(DmMySqlIndex), read.GetType());
            Assert.Equal(isPlain ? [] : index.GetFeatures(), read.GetFeatures());
        }

        // And from that model to a new table, which has the same indexes to the letter
        async Task<List<string>> DefinitionsAsync(string table) =>
            [
                .. (await db.QuerySingleAsync<(string, string)>($"SHOW CREATE TABLE {table}"))
                    .Item2.Split('\n')
                    .Where(l => l.Contains("KEY `ix", StringComparison.Ordinal))
                    .Select(l => l.Trim().TrimEnd(',', ' ').Replace("ixmc_", "ixm_"))
                    .Order(),
            ];

        var copy = new DmTable(null, "ixm_copy", [.. stored.Columns], indexes: [.. stored.Indexes]);
        foreach (var index in copy.Indexes)
        {
            index.IndexName = index.IndexName.Replace("ixm_", "ixmc_");
            index.TableName = "ixm_copy";
        }

        Assert.True(await db.CreateTableIfNotExistsAsync(copy));
        var expected = await DefinitionsAsync("ixm_t");
        Assert.Equal(model.Indexes.Count, expected.Count);
        Assert.Equal(expected, await DefinitionsAsync("ixm_copy"));

        await db.DropTableIfExistsAsync(null, "ixm_t");
        await db.DropTableIfExistsAsync(null, "ixm_copy");
    }

    [Fact]
    public async Task Changed_index_features_replace_the_index_Async()
    {
        using var db = await OpenConnectionAsync();
        var (isMariaDb, canHide, hasVectors) = await GetServerAsync(db);
        await db.DropTableIfExistsAsync(null, "ixm_change");
        DmTable With(DmIndex index) => IndexModel("ixm_change", hasVectors, index);
        await db.CreateTableIfNotExistsAsync(With(new DmIndex("ixm_c", [new("name")])));

        List<DmMySqlIndex> steps =
        [
            new("ixm_c", [new("name")]) { PrefixLengths = [5] },
            new("ixm_c", [new("name")]) { PrefixLengths = [6] },
            new("ixm_c", [new("name")], indexType: DmMySqlIndexType.FullText),
        ];
        if (!isMariaDb)
        {
            steps.Add(new("ixm_c", [new("name")], indexType: DmMySqlIndexType.FullText) { Parser = "ngram" });
            steps.Add(new("ixm_c", [new("name")], indexType: DmMySqlIndexType.FullText));
        }

        if (canHide)
        {
            steps.Add(new("ixm_c", [new("name")]));
            steps.Add(new("ixm_c", [new("name")]) { IsInvisible = true });
        }

        if (hasVectors)
        {
            steps.Add(new("ixm_c", [new("embedding")], indexType: DmMySqlIndexType.Vector) { Options = ["m=8"] });
            steps.Add(new("ixm_c", [new("embedding")], indexType: DmMySqlIndexType.Vector) { Options = ["m=9"] });
        }

        steps.Add(new("ixm_c", [new("place")], indexType: DmMySqlIndexType.Spatial));
        steps.Add(new("ixm_c", [new("name")]));
        foreach (var step in steps)
        {
            Assert.Single((await db.ReconcileTableAsync(With(step))).Drift);
            var result = await db.ReconcileTableAsync(With(step), replaceIndexes: true);
            Assert.True(result.ReplacedIndexes.Count == 1, $"{step}: {string.Join("; ", result.Blocked)}");
            Assert.Equal(step.GetFeatures(), (await db.GetIndexAsync(null, "ixm_change", "ixm_c"))!.GetFeatures());
            Assert.False((await db.ReconcileTableAsync(With(step), replaceIndexes: true)).Changed, step.ToString());
        }

        Assert.Single((await db.GetTableAsync(null, "ixm_change"))!.Indexes);
        await db.DropTableIfExistsAsync(null, "ixm_change");
    }

    [Fact]
    public async Task Invalid_index_features_are_refused_Async()
    {
        using var db = await OpenConnectionAsync();
        var (_, _, hasVectors) = await GetServerAsync(db);
        await db.DropTableIfExistsAsync(null, "ixm_refuse");
        await db.CreateTableIfNotExistsAsync(IndexModel("ixm_refuse", false));
        DmMySqlIndex[] refused =
        [
            new(null, "ixm_refuse", "ixm_r", [new("name")], isUnique: true, indexType: DmMySqlIndexType.FullText),
            new(null, "ixm_refuse", "ixm_r", [new("name")]) { PrefixLengths = [5, 5] },
            new(null, "ixm_refuse", "ixm_r", [new("name")]) { Parser = "ngram" },
            new(null, "ixm_refuse", "ixm_r", [new("name")], indexType: DmMySqlIndexType.FullText) { Parser = "x, DROP COLUMN id" },
            new(null, "ixm_refuse", "ixm_r", [new("place")], indexType: DmMySqlIndexType.Vector) { Options = ["m=8, DROP COLUMN id"] },
        ];
        foreach (var index in refused)
        {
            await Assert.ThrowsAsync<ArgumentException>(() => db.CreateIndexIfNotExistsAsync(index));
        }

        if (!hasVectors)
        {
            var result = await db.ReconcileTableAsync(
                 IndexModel("ixm_refuse", false, new DmMySqlIndex("ixm_v", [new("name")], indexType: DmMySqlIndexType.Vector))
            );
            Assert.True(Assert.Single(result.Blocked).Unsupported);
        }

        await db.DropTableIfExistsAsync(null, "ixm_refuse");
    }

    private static async Task<(bool IsMariaDb, bool CanHide, bool HasVectors)> GetServerAsync(IDbConnection db)
    {
        var text = (await db.ExecuteScalarAsync<string>("SELECT VERSION()"))!;
        var isMariaDb = text.Contains("MariaDB", StringComparison.OrdinalIgnoreCase);
        var version = Version.Parse(Regex.Match(text, @"\d+\.\d+").Value);
        return (
            isMariaDb,
            version >= (isMariaDb ? new Version(10, 6) : new Version(8, 0)),
            isMariaDb && version >= new Version(11, 7)
        );
    }
}

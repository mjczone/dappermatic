using MJCZone.DapperMatic.DataAnnotations;
using MJCZone.DapperMatic.Migrations;
using MJCZone.DapperMatic.Models;

namespace MJCZone.DapperMatic.Tests;

public abstract partial class DatabaseMethodsTests
{
    [Fact]
    protected virtual async Task An_index_for_one_database_takes_the_place_of_the_shared_one_there_Async()
    {
        using var db = await OpenConnectionAsync();
        await db.DropTableIfExistsAsync(null, "ix_provider");
        var provider = db.GetDbProviderType();
        var ownIndex = provider switch
        {
            DbProviderType.PostgreSql => "ixv_only_pg",
            DbProviderType.SqlServer => "ixv_only_ms",
            DbProviderType.MySql => "ixv_only_my",
            _ => "ixv_only_sl",
        };
        var model = DmTableFactory.GetTable(typeof(ProviderIndexes));

        async Task CheckAsync()
        {
            var indexes = (await db.GetTableAsync(null, "ix_provider"))!.Indexes;
            var names = indexes.Select(i => i.IndexName.ToLowerInvariant()).Where(n => n.StartsWith("ixv_")).Order();
            Assert.Equal(["ixv_code", "ixv_name", ownIndex], names);
            var name = indexes.Single(i => i.IndexName.Equals("ixv_name", StringComparison.OrdinalIgnoreCase));
            Assert.False(name.IsUnique);
            Assert.Equal(provider, name.ProviderType);

            // The mark on the column of the shared index does not add another index or constraint
            Assert.Equal(3, indexes.Count(i => !i.IndexName.StartsWith("pk", StringComparison.OrdinalIgnoreCase)));
        }

        // As a new table, and as columns of an existing one
        await db.CreateTableIfNotExistsAsync(model);
        await CheckAsync();
        await db.DropTableIfExistsAsync(null, "ix_provider");
        await db.CreateTableIfNotExistsAsync(null, "ix_provider", [new DmColumn("id", typeof(int), isNullable: false)]);
        var result = await db.ReconcileTableAsync(model, replaceIndexes: true);
        await CheckAsync();
        string[] ignored = [.. new[] { "ixv_only_ms", "ixv_only_my", "ixv_only_pg", "ixv_only_sl" }.Where(n => n != ownIndex)];
        Assert.Equal(ignored, result.IgnoredIndexes.Select(i => i.IndexName).Order());
        Assert.Empty(result.Blocked);
        var again = await db.ReconcileTableAsync(model, replaceIndexes: true);
        Assert.False(again.Changed);

        // The migrator says what it ignores
        await db.DropTableIfExistsAsync(null, "ix_provider");
        await db.DropTableIfExistsAsync(null, "ix_provider_ledger");
        var log = new List<string>();
        var migrator = new DmMigrator(
            new DmMigrationOptions { TableStateTableName = "ix_provider_ledger", Log = e => log.Add(e.Message) }
        ).AddTable<ProviderIndexes>();
        await migrator.MigrateAsync(db);
        await CheckAsync();
        Assert.Contains(log, m => m.Contains("ignored index '", StringComparison.Ordinal) && ignored.All(m.Contains));
        await db.DropTableIfExistsAsync(null, "ix_provider");
        await db.DropTableIfExistsAsync(null, "ix_provider_ledger");
    }

    [DmTable(tableName: "ix_provider")]
    [DmIndex(columnNames: ["code"], indexName: "ixv_code")]
    [DmPostgreSqlIndex(columnNames: ["name DESC"], indexName: "ixv_only_pg", NullsOrders = [DmPostgreSqlNullsOrder.Last])]
    [DmPostgreSqlIndex(columnNames: ["lower(name)"], indexName: "ixv_name", Method = "hash")]
    [DmSqlServerIndex(columnNames: ["name DESC"], indexName: "ixv_only_ms", FillFactor = 80)]
    [DmSqlServerIndex(columnNames: ["name"], indexName: "ixv_name", Compression = DmSqlServerCompression.Page)]
    [DmMySqlIndex(columnNames: ["name"], indexName: "ixv_only_my", PrefixLengths = [5])]
    [DmMySqlIndex(columnNames: ["name"], indexName: "ixv_name", IndexType = DmMySqlIndexType.FullText)]
    [DmSqliteIndex(columnNames: ["name DESC"], indexName: "ixv_only_sl", Collations = ["RTRIM"])]
    [DmSqliteIndex(columnNames: ["name"], indexName: "ixv_name", Collations = ["NOCASE"])]
    private sealed class ProviderIndexes
    {
        [DmColumn("id", isNullable: false)]
        public int Id { get; set; }

        [DmColumn("code")]
        public int? Code { get; set; }

        [DmColumn("name", length: 50)]
        [DmIndex(isUnique: true, indexName: "ixv_name")]
        public string? Name { get; set; }
    }
}

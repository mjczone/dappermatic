using Dapper;
using MJCZone.DapperMatic.DataAnnotations;
using MJCZone.DapperMatic.Models;

namespace MJCZone.DapperMatic.Tests;

public abstract partial class DatabaseMethodsTests
{
    /// <summary>
    /// Version 0.2.0 created text columns as varchar and dates as datetime on SQL Server. Reconciling such a table
    /// leaves them as they are and reports nothing; only a column added now gets the new types.
    /// </summary>
    [Fact]
    protected virtual async Task Columns_created_as_varchar_and_datetime_are_left_alone_Async()
    {
        using var db = await OpenConnectionAsync();
        if (db.GetDbProviderType() != DbProviderType.SqlServer)
        {
            return; // SQL Server types
        }

        var name = DmTableFactory.GetTable(typeof(UpgradedTable)).TableName;
        await db.DropTableIfExistsAsync(null, name);
        await db.ExecuteAsync(
            $"CREATE TABLE {name} (id int NOT NULL CONSTRAINT pk_{name} PRIMARY KEY, label varchar(50) NOT NULL, seen_at datetime NOT NULL)"
        );

        var result = await db.ReconcileTableAsync<UpgradedTable>(applySafeAlterations: true);

        Assert.Empty(result.Drift);
        Assert.Empty(result.Blocked);
        Assert.Empty(result.Altered);
        Assert.Equal(["varchar(50)", "datetime", "nvarchar(50)"], await TypesAsync(db, name, "label", "seen_at", "added"));
        await db.DropTableIfExistsAsync(null, name);
    }

    /// <summary>
    /// A safe alteration keeps everything it does not change, the digits of a datetime2 included, and a text column
    /// grown past what nvarchar can state becomes nvarchar(max), unless an index covers it.
    /// </summary>
    [Fact]
    protected virtual async Task Sql_server_columns_grow_to_max_and_keep_their_precision_Async()
    {
        using var db = await OpenConnectionAsync();
        if (db.GetDbProviderType() != DbProviderType.SqlServer)
        {
            return; // SQL Server types
        }

        var name = DmTableFactory.GetTable(typeof(GrownTable)).TableName;
        await db.DropTableIfExistsAsync(null, name);
        await db.ExecuteAsync(
            $"""
            CREATE TABLE {name} (id int NOT NULL CONSTRAINT pk_{name} PRIMARY KEY, body nvarchar(100) NOT NULL,
                ascii_body varchar(100) NOT NULL, indexed_body nvarchar(100) NOT NULL, seen_at datetime2(3) NOT NULL);
            CREATE INDEX ix_{name}_indexed_body ON {name} (indexed_body);
            """
        );

        var result = await db.ReconcileTableAsync<GrownTable>(applySafeAlterations: true);

        var blocked = Assert.Single(result.Blocked);
        Assert.Contains("indexed_body", blocked.ToString(), StringComparison.OrdinalIgnoreCase);
        Assert.Equal(
            ["nvarchar(max)", "varchar(5000)", "nvarchar(100)", "datetime2(3)"],
            await TypesAsync(db, name, "body", "ascii_body", "indexed_body", "seen_at")
        );
        Assert.True((await db.GetColumnAsync(null, name, "seen_at"))!.IsNullable);
        await db.DropTableIfExistsAsync(null, name);
    }

    private static async Task<List<string?>> TypesAsync(System.Data.IDbConnection db, string table, params string[] columns)
    {
        var types = new List<string?>();
        foreach (var column in columns)
        {
            types.Add((await db.GetColumnAsync(null, table, column))!.GetProviderDataType(db.GetDbProviderType()));
        }

        return types;
    }

    [DmTable(tableName: "upgraded_types")]
    private sealed class UpgradedTable
    {
        [DmPrimaryKeyConstraint]
        [DmColumn("id")]
        public int Id { get; set; }

        [DmColumn("label", length: 50)]
        public string Label { get; set; } = string.Empty;

        [DmColumn("seen_at")]
        public DateTime SeenAt { get; set; }

        [DmColumn("added", length: 50, isNullable: true)]
        public string? Added { get; set; }
    }

    [DmTable(tableName: "grown_types")]
    private sealed class GrownTable
    {
        [DmPrimaryKeyConstraint]
        [DmColumn("id")]
        public int Id { get; set; }

        [DmColumn("body", length: 5000)]
        public string Body { get; set; } = string.Empty;

        [DmColumn("ascii_body", length: 5000)]
        public string AsciiBody { get; set; } = string.Empty;

        [DmColumn("indexed_body", length: 5000)]
        public string IndexedBody { get; set; } = string.Empty;

        [DmColumn("seen_at", isNullable: true)]
        public DateTime? SeenAt { get; set; }
    }
}

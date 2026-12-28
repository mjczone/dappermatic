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

    /// <summary>
    /// Altering a column to match a model that does not say varchar or nvarchar, datetime or datetime2, keeps the one
    /// the column has, also where an index would refuse the change; a model that does say converts it.
    /// </summary>
    [Fact]
    protected virtual async Task Altering_a_column_converts_its_type_only_when_the_model_says_so_Async()
    {
        using var db = await OpenConnectionAsync();
        if (db.GetDbProviderType() != DbProviderType.SqlServer)
        {
            return; // SQL Server types
        }

        const string name = "altered_types";
        await db.DropTableIfExistsAsync(null, name);
        await db.ExecuteAsync(
            $"""
            CREATE TABLE {name} (id int NOT NULL CONSTRAINT pk_{name} PRIMARY KEY, label varchar(50) NOT NULL,
                body varchar(50) NOT NULL, seen_at datetime NOT NULL, made_at datetime NOT NULL,
                doc varchar(50) NOT NULL, code char(2) NOT NULL, ncode nchar(2) NOT NULL);
            CREATE INDEX ix_{name}_doc ON {name} (doc);
            CREATE INDEX ix_{name}_code ON {name} (code);
            CREATE INDEX ix_{name}_ncode ON {name} (ncode);
            CREATE INDEX ix_{name}_label ON {name} (label);
            CREATE INDEX ix_{name}_seen_at ON {name} (seen_at);
            """
        );

        var seenAt = new DmColumn(null, name, "seen_at", typeof(DateTime), isNullable: true);
        Assert.True(await db.AlterColumnIfExistsAsync(new DmColumn(null, name, "label", typeof(string), length: 50, isNullable: true)));
        Assert.True(await db.AlterColumnIfExistsAsync(seenAt));
        Assert.Equal(["varchar(50)", "datetime"], await TypesAsync(db, name, "label", "seen_at"));
        Assert.True((await db.GetColumnAsync(null, name, "label"))!.IsNullable);
        Assert.True((await db.GetColumnAsync(null, name, "seen_at"))!.IsNullable);
        Assert.Empty(seenAt.ProviderDataTypes); // the definition passed in is not changed

        // A type only another database has says nothing about this one, and fixed-length columns stay so.
        var doc = new DmColumn(null, name, "doc", typeof(string), length: 50, isNullable: true);
        doc.SetProviderDataType(DbProviderType.Other, "jsonb");
        Assert.True(await db.AlterColumnIfExistsAsync(doc));
        Assert.True(await db.AlterColumnIfExistsAsync(new DmColumn(null, name, "code", typeof(string), length: 2, isNullable: true)));
        Assert.True(await db.AlterColumnIfExistsAsync(new DmColumn(null, name, "ncode", typeof(string), length: 2, isNullable: true)));
        Assert.Equal(["varchar(50)", "char(2)", "nchar(2)"], await TypesAsync(db, name, "doc", "code", "ncode"));
        Assert.True((await db.GetColumnAsync(null, name, "code"))!.IsNullable);

        Assert.True(await db.AlterColumnIfExistsAsync(new DmColumn(null, name, "body", typeof(string), length: 50, isUnicode: true)));
        Assert.True(await db.AlterColumnIfExistsAsync(null, name, "made_at", "datetime2", isNullable: false));
        Assert.Equal(["nvarchar(50)", "datetime2"], await TypesAsync(db, name, "body", "made_at"));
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

using Dapper;
using MJCZone.DapperMatic.DataAnnotations;
using MJCZone.DapperMatic.Models;
using MJCZone.DapperMatic.TypeMapping;

namespace MJCZone.DapperMatic.Tests;

public abstract partial class DapperMaticDmlTypeMappingTests
{
    /// <summary>
    /// A model that says nothing about its columns beyond their .NET types keeps every character and every
    /// fraction of a second the database can hold. On SQL Server that takes nvarchar and datetime2: varchar stores
    /// other alphabets as question marks, and datetime rounds to 3 milliseconds.
    /// </summary>
    [Fact]
    protected virtual async Task Text_and_dates_are_stored_whole_without_annotations_Async()
    {
        using var db = await OpenConnectionAsync();
        await InitFreshSchemaAsync(db, null);
        DapperMaticTypeMapping.Initialize(
            new DapperMaticMappingOptions { HandlerPrecedence = TypeHandlerPrecedence.OverrideExisting }
        );

        var table = DmTableFactory.GetTable(typeof(PlainDefaults));
        await db.CreateTableIfNotExistsAsync(table);

        if (db.GetDbProviderType() == DbProviderType.SqlServer)
        {
            async Task<string?> TypeOf(string column) =>
                (await db.GetColumnAsync(null, table.TableName, column))!.GetProviderDataType(DbProviderType.SqlServer);

            Assert.Equal("nvarchar(100)", await TypeOf("name"));
            Assert.Equal("nvarchar(max)", await TypeOf("notes"));
            Assert.Equal("nchar(1)", await TypeOf("initial"));
            Assert.Equal("nvarchar(max)", await TypeOf("long_text")); // nvarchar cannot state 5,000
            Assert.Equal("varchar(100)", await TypeOf("code"));
            Assert.Equal("varchar(5000)", await TypeOf("long_code"));
            Assert.Equal("varchar(32)", await TypeOf("app_version")); // only ever ASCII
            Assert.Equal("datetime2", await TypeOf("seen_at"));
            Assert.Equal("datetime2(3)", await TypeOf("seen_ms"));
        }

        // A microsecond, which every provider keeps, and which datetime does not.
        var seen = new DateTime(2026, 12, 26, 10, 11, 12, DateTimeKind.Unspecified).AddTicks(1234560);
        // Not every connection can carry every character: MySql.Data uses the server's character set unless the
        // connection string says CharSet=utf8mb4, and that is latin1 on MySQL 5.7 and older MariaDB.
        var latinOnly =
            db.GetDbProviderType() == DbProviderType.MySql
            && await db.ExecuteScalarAsync<string>("SELECT @@character_set_client") == "latin1";
        var row = new PlainDefaults
        {
            Id = 1,
            Name = latinOnly ? "Café" : "Žluťoučký 日本語 Ελληνικά",
            Notes = latinOnly ? "Ünïcödé" : "Дневник 한국어",
            Initial = latinOnly ? 'é' : '日',
            LongText = latinOnly ? "Größe" : "日本",
            Code = "ABC",
            LongCode = "DEF",
            AppVersion = new Version(1, 2, 3),
            SeenAt = seen,
            SeenMs = new DateTime(2026, 12, 26, 10, 11, 12, DateTimeKind.Unspecified).AddMilliseconds(123),
        };
        await db.ExecuteAsync(
            $"""
            INSERT INTO {table.TableName} (id, name, notes, initial, long_text, code, long_code, app_version, seen_at, seen_ms, maybe_at)
            VALUES (@Id, @Name, @Notes, @Initial, @LongText, @Code, @LongCode, @AppVersion, @SeenAt, @SeenMs, @MaybeAt)
            """,
            row
        );

        var read = await db.QuerySingleAsync<PlainDefaults>($"SELECT * FROM {table.TableName}");
        Assert.Equal(
            (row.Name, row.Notes, row.Initial, row.LongText, row.Code, row.LongCode, row.AppVersion),
            (read.Name, read.Notes, read.Initial, read.LongText, read.Code, read.LongCode, read.AppVersion)
        );
        Assert.Equal(row.SeenAt, read.SeenAt, TimeSpan.FromMilliseconds(4)); // compared exactly below
        Assert.Equal((row.SeenMs, null), (read.SeenMs, read.MaybeAt));

        var providerType = db.GetDbProviderType();
        var sendsDateTime2 = SqlMapper.HasTypeHandler(typeof(DateTime));
        Assert.Equal(DapperMaticTypeMapping.Options.SendDateTimeAsDateTime2 ?? false, sendsDateTime2);
        if (providerType == DbProviderType.SqlServer && !sendsDateTime2)
        {
            Output.WriteLine(
                "Not run here: Dapper sends datetime, which does not equal a datetime2, unless SendDateTimeAsDateTime2 is "
                    + "on. The MJCZone.DapperMatic.Tests.JsonCollections project runs this test with it on."
            );
            return;
        }

        // A date read from a column finds its row again, however it is passed.
        async Task<int> Count(string where, object parameters) =>
            await db.ExecuteScalarAsync<int>($"SELECT COUNT(*) FROM {table.TableName} WHERE {where}", parameters);

        Assert.Equal(row.SeenAt, read.SeenAt);
        Assert.Equal(1, await Count("seen_at = @at", new { at = read.SeenAt }));
        Assert.Equal(1, await Count("seen_at = @at", new { at = (DateTime?)read.SeenAt }));
        var dynamicParameters = new DynamicParameters();
        dynamicParameters.Add("at", read.SeenAt);
        Assert.Equal(1, await Count("seen_at = @at", dynamicParameters));
        Assert.Equal(read.SeenAt, await db.ExecuteScalarAsync<DateTime>($"SELECT MAX(seen_at) FROM {table.TableName}"));

        // Dapper calls no handler for the values of an IN list, so with one, a list does not match on SQL Server or
        // MySql.Data, as SendDateTimeAsDateTime2 says. The other drivers are not affected.
        if (!sendsDateTime2 || providerType is not (DbProviderType.SqlServer or DbProviderType.MySql))
        {
            // PostgreSQL takes an array. Elsewhere the list must be a type without a handler for IN to expand it, and
            // the JsonCollections project has one for every declared collection of dates: DynamicParameters goes by the
            // type of the value instead, here an iterator's.
            var isPostgreSql = providerType == DbProviderType.PostgreSql;
            var ats = new[] { 0, 1 }.Select(days => read.SeenAt.AddDays(days));
            var listParameters = new DynamicParameters();
            listParameters.Add("ats", isPostgreSql ? ats.ToArray() : ats);
            Assert.Equal(1, await Count(isPostgreSql ? "seen_at = ANY(@ats)" : "seen_at IN @ats", listParameters));
        }
    }

    [DmTable(tableName: "plain_defaults")]
    private sealed class PlainDefaults
    {
        [DmPrimaryKeyConstraint]
        [DmColumn("id")]
        public int Id { get; set; }

        [DmColumn("name", length: 100)]
        public string Name { get; set; } = string.Empty;

        [DmColumn("notes")]
        public string Notes { get; set; } = string.Empty;

        [DmColumn("initial")]
        public char Initial { get; set; }

        [DmColumn("long_text", length: 5000)]
        public string LongText { get; set; } = string.Empty;

        [DmColumn("code", length: 100, isUnicode: false)]
        public string Code { get; set; } = string.Empty;

        [DmColumn("long_code", length: 5000, isUnicode: false)]
        public string LongCode { get; set; } = string.Empty;

        [DmColumn("app_version")]
        public Version AppVersion { get; set; } = new(0, 0);

        [DmColumn("seen_at")]
        public DateTime SeenAt { get; set; }

        [DmColumn("seen_ms", precision: 3)]
        public DateTime SeenMs { get; set; }

        [DmColumn("maybe_at", isNullable: true)]
        public DateTime? MaybeAt { get; set; }
    }
}

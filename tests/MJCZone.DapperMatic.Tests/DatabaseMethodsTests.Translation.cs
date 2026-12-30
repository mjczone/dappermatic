using System.Data;
using System.Data.Common;
using System.Globalization;
using Dapper;
using MJCZone.DapperMatic.Models;

namespace MJCZone.DapperMatic.Tests;

public abstract partial class DatabaseMethodsTests
{
    // The order of the databases in TranslationCases
    private static readonly DbProviderType[] TranslatedProviders =
    [
        DbProviderType.SqlServer,
        DbProviderType.PostgreSql,
        DbProviderType.MySql,
        DbProviderType.Sqlite,
    ];

    // The databases that the stored texts of TranslationCases come from
    private static readonly DbProviderType[] StoredProviders =
    [
        DbProviderType.SqlServer,
        DbProviderType.PostgreSql,
        DbProviderType.MySql,
        DbProviderType.MySql,
        DbProviderType.Sqlite,
    ];

    // What this server stores must translate to the same SQL as what the server of the test case stored
    [Fact]
    protected virtual async Task Stored_sql_translates_to_every_other_database_Async()
    {
        using var db = await OpenConnectionAsync();
        var self = db.GetDbProviderType();
        var position = Array.IndexOf(TranslatedProviders, self);
        var failures = new List<string>();

        async Task TestAsync(string kind, TranslationCase test, string definition, Func<DmTable, string?> get)
        {
            const string TableName = "stored_sql";
            await db.DropTableIfExistsAsync(null, TableName);
            await db.ExecuteAsync($"CREATE TABLE {TableName} ({TranslationCases.Columns[position]}, {definition})");
            var stored = (await db.GetTableAsync(null, TableName))!;
            foreach (var target in TranslatedProviders.Where(p => p != self))
            {
                var translation = stored.TranslateTo(target);
                failures.AddRange(translation.NotTranslated.Select(p => $"{kind} {test.Name} to {target}: {p}"));
                var expected = StoredProviders
                    .Select((p, i) => (Provider: p, Sql: test.Stored[i]))
                    .Where(s => s.Provider == self && s.Sql is not null)
                    .Select(s => get(WithStoredSql(kind, test, s.Sql!, stored).TranslateTo(target, self).Table))
                    .ToList();
                if (expected.Count > 0 && !expected.Contains(get(translation.Table)))
                {
                    failures.Add($"{kind} {test.Name} to {target}: {get(translation.Table)} instead of {expected[0]}");
                }
            }

            await db.DropTableIfExistsAsync(null, TableName);
        }

        if (await db.SupportsCheckConstraintsAsync())
        {
            foreach (var test in TranslationCases.Checks)
            {
                await TestAsync("check", test, $"CONSTRAINT ck_stored CHECK ({test.Sql[position]})", GetStoredCheck);
            }
        }

        foreach (var test in TranslationCases.Defaults.Where(t => t.Sql[position] is not null))
        {
            await TestAsync(
                "default",
                test,
                $"c {test.Types[position]} DEFAULT {test.Sql[position]}",
                GetStoredDefault
            );
        }

        foreach (var test in TranslationCases.GeneratedColumns)
        {
            var (type, sql) = (test.Types[position], test.Sql[position]);
            await TestAsync(
                "generated",
                test,
                self == DbProviderType.SqlServer
                    ? $"c AS ({sql}) PERSISTED"
                    : $"c {type} GENERATED ALWAYS AS ({sql}) STORED",
                GetStoredGenerated
            );
        }

        Assert.True(failures.Count == 0, string.Join(Environment.NewLine, failures));
    }

    // SQL from every other database must do the same here
    [Fact]
    protected virtual async Task Translated_sql_does_the_same_here_Async()
    {
        using var db = await OpenConnectionAsync();
        var self = db.GetDbProviderType();
        var position = Array.IndexOf(TranslatedProviders, self);
        var hasExpressionDefaults = await HasExpressionDefaultsAsync(db);
        var failures = new List<string>();
        var plain = new DmTable(
            null,
            "translated_sql",
            [
                new DmColumn("i", typeof(int)) { IsNullable = true },
                new DmColumn("j", typeof(int)) { IsNullable = true },
                new DmColumn("d", typeof(decimal), precision: 10, scale: 2) { IsNullable = true },
                new DmColumn("f", typeof(double)) { IsNullable = true },
                new DmColumn("b", typeof(bool)) { IsNullable = true },
                new DmColumn("s", typeof(string), length: 50) { IsNullable = true },
                new DmColumn("s2", typeof(string), length: 50) { IsNullable = true },
                new DmColumn("dt", typeof(DateTime)) { IsNullable = true },
                new DmColumn("dd", typeof(DateOnly)) { IsNullable = true },
            ]
        );

        async Task TestAsync(string kind, TranslationCase test, Func<DmTable, string?> get, Func<Task> verify)
        {
            for (var i = 0; i < StoredProviders.Length; i++)
            {
                if (StoredProviders[i] == self || test.Stored[i] is not { } sql)
                {
                    continue;
                }

                var translation = WithStoredSql(kind, test, sql, plain).TranslateTo(self, StoredProviders[i]);
                var name = $"{kind} {test.Name} from {StoredProviders[i]}, {sql} => {get(translation.Table)}";
                failures.AddRange(translation.NotTranslated.Select(p => $"{name}: {p}"));
                if (!hasExpressionDefaults && kind == "default" && get(translation.Table)?.StartsWith('(') == true)
                {
                    continue;
                }

                try
                {
                    await db.DropTableIfExistsAsync(null, plain.TableName);
                    Assert.True(await db.CreateTableIfNotExistsAsync(translation.Table));
                    await verify();
                }
                catch (Exception exception) when (exception is not OutOfMemoryException)
                {
                    failures.Add($"{name}: {exception.Message}");
                }
            }
        }

        Task InsertAsync(string values)
        {
            var assignments = values.Split(',').Select(v => v.Split('=', 2)).ToList();
            var sql =
                $"INSERT INTO translated_sql ({string.Join(", ", assignments.Select(a => a[0]))}) VALUES ({string.Join(", ", assignments.Select(a => a[1]))})";
            return db.ExecuteAsync(
                self == DbProviderType.PostgreSql ? sql : sql.Replace("TRUE", "1").Replace("FALSE", "0")
            );
        }

        if (await db.SupportsCheckConstraintsAsync())
        {
            foreach (var test in TranslationCases.Checks)
            {
                await TestAsync(
                    "check",
                    test,
                    GetStoredCheck,
                    async () =>
                    {
                        await InsertAsync(test.Accepted);
                        await Assert.ThrowsAnyAsync<DbException>(() => InsertAsync(test.Refused));
                    }
                );
            }
        }

        foreach (var test in TranslationCases.Defaults)
        {
            await TestAsync("default", test, GetStoredDefault, () => VerifyAsync(test, "i=1"));
        }

        foreach (var test in TranslationCases.GeneratedColumns)
        {
            await TestAsync(
                "generated",
                test,
                GetStoredGenerated,
                () => VerifyAsync(test, "i=3,j=2,d=1.25,s='Ab',s2='c',b=TRUE,dt='2020-02-01 10:00:00'")
            );
        }

        await db.DropTableIfExistsAsync(null, plain.TableName);
        Assert.True(failures.Count == 0, string.Join(Environment.NewLine, failures));

        async Task VerifyAsync(TranslationCase test, string row)
        {
            await InsertAsync(row);
            const string Query = "SELECT c FROM translated_sql";
            switch (test.Value)
            {
                case "null":
                    Assert.Null(await db.ExecuteScalarAsync<object?>(Query));
                    break;
                case "guid":
                    Assert.NotEqual(Guid.Empty, Guid.Parse((await db.ExecuteScalarAsync<object>(Query))!.ToString()!));
                    break;
                case "instant":
                    var instant = await ReadTimeAsync();
                    Assert.InRange(instant - DateTimeOffset.UtcNow, TimeSpan.FromMinutes(-5), TimeSpan.FromMinutes(5));
                    break;
                case "now" or "utcnow":
                    var time = await ReadTimeAsync();
                    Assert.InRange(time - DateTimeOffset.UtcNow, TimeSpan.FromHours(-15), TimeSpan.FromHours(15));
                    break;
                case "today":
                    var today = await ReadTimeAsync();
                    Assert.InRange((today.Date - DateTime.UtcNow.Date).Days, -1, 1);
                    break;
                default:
                    Assert.Equal(test.Value, await ReadAsync(test.DotnetType));
                    break;
            }

            // Each driver has its own type for a date
            async Task<DateTimeOffset> ReadTimeAsync() =>
                await db.ExecuteScalarAsync<object>(Query) switch
                {
                    DateTimeOffset time => time,
                    DateTime time => new DateTimeOffset(DateTime.SpecifyKind(time, DateTimeKind.Utc)),
                    DateOnly date => new DateTimeOffset(date.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc)),
                    var text => DateTimeOffset.Parse(
                        text!.ToString()!,
                        CultureInfo.InvariantCulture,
                        DateTimeStyles.AssumeUniversal
                    ),
                };

            async Task<string> ReadAsync(Type type) =>
                type switch
                {
                    _ when type == typeof(bool) => (await db.QuerySingleAsync<bool>(Query)).ToString(),
                    _ when type == typeof(DateTime) => (await ReadTimeAsync()).ToString(
                        "yyyy-MM-dd HH:mm:ss",
                        CultureInfo.InvariantCulture
                    ),
                    _ when type == typeof(DateOnly) => (await ReadTimeAsync()).ToString(
                        "yyyy-MM-dd",
                        CultureInfo.InvariantCulture
                    ),
                    _ when type == typeof(decimal) || type == typeof(double) => (
                        await db.QuerySingleAsync<double>(Query)
                    ).ToString(CultureInfo.InvariantCulture),
                    _ => (await db.QuerySingleAsync<string>(Query)).Trim(),
                };
        }
    }

    // From SQLite to this database, and from here to another SQLite database
    [Fact]
    protected virtual async Task Table_can_be_copied_to_another_kind_of_database_and_back_Async()
    {
        using var db = await OpenConnectionAsync();
        var self = db.GetDbProviderType();
        using var first = new Microsoft.Data.Sqlite.SqliteConnection("Data Source=:memory:");
        await first.OpenAsync();
        await first.ExecuteAsync(
            "CREATE TABLE copy_owners (id INTEGER PRIMARY KEY AUTOINCREMENT, name varchar(50) NOT NULL)"
        );
        await first.ExecuteAsync(
            """
            CREATE TABLE copy_projects (
                id INTEGER PRIMARY KEY AUTOINCREMENT,
                owner_id INTEGER NOT NULL,
                code varchar(20) NOT NULL,
                status varchar(20) NOT NULL DEFAULT 'new',
                is_active boolean NOT NULL DEFAULT 1,
                quantity int NOT NULL DEFAULT 0,
                price decimal(10,2) NOT NULL DEFAULT 1.50,
                total decimal(12,2) GENERATED ALWAYS AS (quantity * price) STORED,
                created datetime NOT NULL DEFAULT CURRENT_TIMESTAMP,
                CONSTRAINT uc_copy_projects_code UNIQUE (code),
                CONSTRAINT ck_copy_projects_status CHECK (status IN ('new', 'update', 'done')),
                CONSTRAINT ck_copy_projects_quantity CHECK (quantity >= 0 AND (is_active OR quantity = 0)),
                CONSTRAINT fk_copy_projects_owner FOREIGN KEY (owner_id) REFERENCES copy_owners (id) ON DELETE CASCADE
            )
            """
        );
        await first.ExecuteAsync("CREATE INDEX ix_copy_projects_created ON copy_projects (created DESC, status)");
        await first.ExecuteAsync("CREATE INDEX ix_copy_projects_active ON copy_projects (quantity) WHERE is_active");

        await DropAsync(db);
        await CopyAsync(first, db);
        await VerifyAsync(db);

        using var second = new Microsoft.Data.Sqlite.SqliteConnection("Data Source=:memory:");
        await second.OpenAsync();
        await CopyAsync(db, second);
        await VerifyAsync(second);
        await DropAsync(db);

        static async Task DropAsync(IDbConnection connection)
        {
            await connection.DropTableIfExistsAsync(null, "copy_projects");
            await connection.DropTableIfExistsAsync(null, "copy_owners");
        }

        async Task CopyAsync(IDbConnection source, IDbConnection target)
        {
            foreach (var tableName in new[] { "copy_owners", "copy_projects" })
            {
                var translation = (await source.GetTableAsync(null, tableName))!.TranslateTo(
                    target.GetDbProviderType()
                );

                // MySQL has no conditions on indexes, and before 8.0.13 no expressions as defaults
                Assert.Equal(
                    self == DbProviderType.MySql && target == db && tableName == "copy_projects"
                        ? ["ix_copy_projects_active"]
                        : [],
                    translation.NotTranslated.Select(p => p.Name)
                );
                if (target == db && !await HasExpressionDefaultsAsync(db))
                {
                    translation.Table.DefaultConstraints.ForEach(d =>
                        d.Expression = d.Expression.StartsWith('(') ? "CURRENT_TIMESTAMP(6)" : d.Expression
                    );
                    translation.Table.Columns.ForEach(c =>
                        c.DefaultExpression =
                            c.DefaultExpression?.StartsWith('(') == true ? "CURRENT_TIMESTAMP(6)" : c.DefaultExpression
                    );
                }

                Assert.True(await target.CreateTableIfNotExistsAsync(translation.Table));
            }
        }

        async Task VerifyAsync(IDbConnection connection)
        {
            if (connection.GetDbProviderType() == DbProviderType.Sqlite)
            {
                await connection.ExecuteAsync("PRAGMA foreign_keys = 1");
            }

            await connection.ExecuteAsync("INSERT INTO copy_owners (name) VALUES ('one')");

            // A copy from MySQL or SQLite goes on from the next number of the original
            var owner = await connection.ExecuteScalarAsync<int>("SELECT MAX(id) FROM copy_owners");
            const string Insert = "INSERT INTO copy_projects (owner_id, code, status, quantity, price) VALUES";
            await connection.ExecuteAsync($"INSERT INTO copy_projects (owner_id, code) VALUES ({owner}, 'a')");
            await connection.ExecuteAsync($"{Insert} ({owner}, 'b', 'update', 3, 1.25)");

            var totals = await connection.QueryAsync<decimal>("SELECT total FROM copy_projects ORDER BY code");
            Assert.Equal([0m, 3.75m], totals);
            var row = await connection.QuerySingleAsync<(
                string Status,
                bool IsActive,
                decimal Price,
                DateTime Created
            )>("SELECT status, is_active, price, created FROM copy_projects WHERE code = 'a'");
            Assert.Equal(("new", true, 1.5m), (row.Status, row.IsActive, row.Price));

            // The current time can be that of the time zone of the server
            Assert.InRange(row.Created - DateTime.UtcNow, TimeSpan.FromHours(-15), TimeSpan.FromHours(15));

            // MySQL 5.7 forgets checks, so there is none to copy from it
            if (await db.SupportsCheckConstraintsAsync())
            {
                await Assert.ThrowsAnyAsync<DbException>(() =>
                    connection.ExecuteAsync($"{Insert} ({owner}, 'c', 'old', 1, 1)")
                );
                await Assert.ThrowsAnyAsync<DbException>(() =>
                    connection.ExecuteAsync($"{Insert} ({owner}, 'c', 'new', -1, 1)")
                );
            }

            await Assert.ThrowsAnyAsync<DbException>(() => connection.ExecuteAsync($"{Insert} ({owner}, 'a', 'new', 1, 1)"));
            await Assert.ThrowsAnyAsync<DbException>(() => connection.ExecuteAsync($"{Insert} (9, 'c', 'new', 1, 1)"));

            var table = (await connection.GetTableAsync(null, "copy_projects"))!;
            Assert.Contains(table.Indexes, i => i.IndexName == "ix_copy_projects_active");
            var index = table.Indexes.Single(i => i.IndexName == "ix_copy_projects_created");
            Assert.Equal(["created", "status"], index.Columns.Select(c => c.ColumnName));

            await connection.ExecuteAsync("DELETE FROM copy_owners");
            Assert.Equal(0, await connection.ExecuteScalarAsync<int>("SELECT COUNT(*) FROM copy_projects"));
        }
    }

    private static string? GetStoredCheck(DmTable table) => table.CheckConstraints.FirstOrDefault()?.Expression;

    private static string? GetStoredDefault(DmTable table) => table.DefaultConstraints.FirstOrDefault()?.Expression;

    private static string? GetStoredGenerated(DmTable table) =>
        table.Columns.Find(c => c.ColumnName.Equals("c", StringComparison.OrdinalIgnoreCase))?.GeneratedExpression;

    // MySQL accepts expressions as defaults since 8.0.13
    private static async Task<bool> HasExpressionDefaultsAsync(IDbConnection db) =>
        db.GetDbProviderType() != DbProviderType.MySql
        || !(await db.ExecuteScalarAsync<string>("SELECT VERSION()"))!.StartsWith("5.", StringComparison.Ordinal);

    // A table with one piece of SQL, as a server gives it back
    private static DmTable WithStoredSql(string kind, TranslationCase test, string sql, DmTable plain)
    {
        var table = new DmTable(
            null,
            plain.TableName,
            [
                .. plain
                    .Columns.Where(c => !c.ColumnName.Equals("c", StringComparison.OrdinalIgnoreCase))
                    .Select(c => new DmColumn(
                        c.ColumnName,
                        c.DotnetType!,
                        length: c.Length,
                        precision: c.Precision,
                        scale: c.Scale
                    )
                    {
                        IsNullable = true,
                    }),
            ]
        );
        if (kind == "check")
        {
            table.CheckConstraints.Add(new DmCheckConstraint(null, table.TableName, null, "ck_stored", sql));
            return table;
        }

        var size = System.Text.RegularExpressions.Regex.Matches(test.Types[0] ?? string.Empty, @"\d+");
        var isDecimal = test.DotnetType == typeof(decimal);
        var column = new DmColumn("c", test.DotnetType)
        {
            IsNullable = true,
            Length = test.DotnetType == typeof(string) && size.Count > 0 ? int.Parse(size[0].Value) : null,
            Precision = isDecimal ? int.Parse(size[0].Value) : null,
            // SQL Server takes the scale from the expression
            Scale = isDecimal ? plain.Columns.Find(c => c.ColumnName == "c")?.Scale ?? int.Parse(size[1].Value) : null,
        };
        table.Columns.Add(column);
        if (kind == "default")
        {
            table.DefaultConstraints.Add(new DmDefaultConstraint(null, table.TableName, "c", "df_stored", sql));
        }
        else
        {
            column.GeneratedExpression = sql;
            column.IsStored = true;
        }

        return table;
    }
}

using System.Data;
using System.Text.RegularExpressions;
using Dapper;
using MJCZone.DapperMatic.Models;

namespace MJCZone.DapperMatic.Tests;

/// <summary>
/// A model that is read from the database has to create the same table again.
/// </summary>
public abstract partial class DatabaseMethodsTests
{
    [Fact]
    protected virtual async Task A_table_that_was_read_creates_the_same_table_again_Async()
    {
        using var db = await OpenConnectionAsync();
        var schema = db.SupportsSchemas() ? "rt" : null;
        await db.CreateSchemaIfNotExistsAsync("rt");
        foreach (var name in new[] { "rt_items", "rt_parents", "rt_simple" })
        {
            await db.DropTableIfExistsAsync(schema, name);
        }

        var parents = new DmTable(
            schema,
            "rt_parents",
            [
                new DmColumn("region", typeof(string), length: 20, isNullable: false),
                new DmColumn("number", typeof(int), isNullable: false),
                new DmColumn("name", typeof(string), length: 50),
            ],
            new DmPrimaryKeyConstraint("pk_of_parents", [new("region"), new("number")])
        );
        var items = new DmTable(
            schema,
            "rt_items",
            [
                new DmColumn("id", typeof(int), isNullable: false, isPrimaryKey: true, isAutoIncrement: true),
                new DmColumn("region", typeof(string), length: 20),
                new DmColumn("number", typeof(int), isNullable: true),
                new DmColumn("code", typeof(string), length: 10, isNullable: false, isUnicode: false),
                new DmColumn("name", typeof(string), length: 100, isNullable: true),
                new DmColumn("notes", typeof(string), isNullable: true),
                new DmColumn("price", typeof(decimal), precision: 12, scale: 4),
                new DmColumn("weight", typeof(double), isNullable: true),
                new DmColumn("is_active", typeof(bool), isNullable: false, defaultExpression: "1"),
                new DmColumn("quantity", typeof(long), isNullable: false, defaultExpression: "-5"),
                new DmColumn("status", typeof(string), length: 30, defaultExpression: "'it''s (new)'"),
                new DmColumn("reference", typeof(Guid), isUnique: true),
                new DmColumn("made_at", typeof(DateTime), isNullable: true),
                new DmColumn("made_on", typeof(DateOnly)),
                new DmColumn("photo", typeof(byte[]), isNullable: true),
            ],
            null,
            [
                new DmCheckConstraint("quantity", "ck_quantity", "quantity > -10"),
                new DmCheckConstraint(null, "ck_nested", "price > 0 OR (weight > 0 AND (quantity > 0))"),
                new DmCheckConstraint("notes", "ck_notes", "notes IN ('a', 'b)', 'it''s')"),
                new DmCheckConstraint("name", "ck_name", "name <> 'x' AND (name <> 'CHECK (y)')"),
            ],
            [],
            [
                new DmUniqueConstraint("uc_code", [new("code")]),
                new DmUniqueConstraint("uc_two", [new("name"), new("region")]),
            ],
            [
                new DmForeignKeyConstraint(
                    "fk_parent",
                    [new("region"), new("number")],
                    "rt_parents",
                    [new("region"), new("number")],
                    db.GetDbProviderType() == DbProviderType.SqlServer ? DmForeignKeyAction.NoAction : DmForeignKeyAction.Cascade
                ),
            ],
            [
                new DmIndex("ix_price", [new("price", DmColumnOrder.Descending), new("name")]),
                new DmIndex("ux_made", [new("made_at")], isUnique: true),
            ]
        );
        if (db.GetDbProviderType() == DbProviderType.PostgreSql)
        {
            items.Columns.Single(c => c.ColumnName == "is_active").DefaultExpression = "true";
        }

        // What each database has of its own: a function, the current time, and a column that numbers itself
        var version = await db.GetDatabaseVersionAsync();
        var hasFunctions = db.GetDbProviderType() != DbProviderType.MySql || version.Major is 8 or 9 or >= 10;
        items.Columns.AddRange(
            [
                new DmColumn(
                    "stamp",
                    typeof(DateTime),
                    isNullable: true,
                    defaultExpression: db.GetDbProviderType() == DbProviderType.MySql ? "CURRENT_TIMESTAMP(6)" : "CURRENT_TIMESTAMP"
                ),
                new DmColumn("blank", typeof(string), length: 10, defaultExpression: "''"),
                new DmColumn("shout", typeof(string), length: 10, defaultExpression: hasFunctions ? "(upper('it''s'))" : "'x'"),
            ]
        );

        // Another table with the same names of columns, and a name that the first one matches as a pattern
        var simple = new DmTable(schema, "rt_simple", [new DmColumn("name", typeof(string), length: 100, isUnique: true)]);
        if (db.GetDbProviderType() == DbProviderType.PostgreSql)
        {
            simple.Columns.Add(new DmColumn("number", typeof(int), new() { [DbProviderType.PostgreSql] = "serial" }));
        }

        await db.CreateTablesIfNotExistsAsync([parents, items, simple]);

        foreach (var model in new[] { items, parents, simple })
        {
            Assert.Empty((await db.GetTableReconciliationPlanAsync(model)).Drift);
            var read = await AssertCreatesTheSameAgainAsync(db, schema, model.TableName);
            foreach (var column in read.Columns)
            {
                var declared = model.Columns.Single(c => c.ColumnName == column.ColumnName);
                Assert.Equal(declared.IsNullable, column.IsNullable);
                Assert.Equal(declared.IsUnique || (model == items && column.ColumnName is ("code" or "made_at")), column.IsUnique);
            }
        }
    }

    [Fact]
    protected virtual async Task Every_type_reads_back_as_the_same_type_Async()
    {
        using var db = await OpenConnectionAsync();
        var failures = new List<string>();
        foreach (var type in RoundTripTypes)
        {
            await db.DropTableIfExistsAsync(null, "rt_types");
            var column = new DmColumn("value", type);
            await db.CreateTableIfNotExistsAsync(new DmTable(null, "rt_types", [new DmColumn("id", typeof(int)), column]));
            var before = await GetDefinitionAsync(db, null, "rt_types");
            var read = (await db.GetTableAsync(null, "rt_types"))!;
            await db.DropTableIfExistsAsync(null, "rt_types");
            try
            {
                await db.CreateTableIfNotExistsAsync(read);
                var after = await GetDefinitionAsync(db, null, "rt_types");
                if (!before.SequenceEqual(after))
                {
                    failures.Add($"{type}: {string.Join("; ", before.Except(after))} => {string.Join("; ", after.Except(before))}");
                }
            }
            catch (System.Data.Common.DbException ex)
            {
                failures.Add($"{type}: {ex.Message}");
            }
        }

        await db.DropTableIfExistsAsync(null, "rt_types");
        Assert.True(failures.Count == 0, string.Join("\n", failures));
    }

    private static readonly Type[] RoundTripTypes =
    [
        typeof(bool), typeof(byte), typeof(sbyte), typeof(short), typeof(ushort), typeof(int), typeof(uint), typeof(long),
        typeof(ulong), typeof(Half), typeof(float), typeof(double), typeof(decimal), typeof(Int128),
        typeof(System.Numerics.BigInteger), typeof(char), typeof(string), typeof(char[]), typeof(Guid), typeof(DateTime),
        typeof(DateTimeOffset), typeof(DateOnly), typeof(TimeOnly), typeof(TimeSpan), typeof(byte[]), typeof(Uri), typeof(Version),
        typeof(DayOfWeek), typeof(string[]), typeof(int[]), typeof(Guid[]), typeof(List<string>), typeof(Dictionary<string, string>),
        typeof(System.Text.Json.JsonDocument), typeof(System.Xml.Linq.XDocument), typeof(System.Net.IPAddress),
        typeof(System.Net.NetworkInformation.PhysicalAddress), typeof(System.Net.IPNetwork),
    ];

    /// <summary>
    /// Reads a table, drops it, creates it from what was read, and compares what the database says about both.
    /// </summary>
    /// <returns>The table as it was read.</returns>
    protected static async Task<DmTable> AssertCreatesTheSameAgainAsync(IDbConnection db, string? schema, string tableName)
    {
        var before = await GetDefinitionAsync(db, schema, tableName);
        var read = (await db.GetTableAsync(schema, tableName))!;

        // What was read is what is there
        var plan = await db.GetTableReconciliationPlanAsync(read, applySafeAlterations: true, replaceIndexes: true, updateGeneratedColumns: true, updateCollations: true);
        Assert.True(plan.Drift.Count == 0, string.Join("\n", plan.Drift));
        Assert.True(plan.Blocked.Count == 0, string.Join("\n", plan.Blocked));
        Assert.False(plan.HasChanges, string.Join("; ", [.. plan.Additions, .. plan.GeneratedColumnUpdates, .. plan.CollationUpdates]));

        var referencing = (await db.GetTablesAsync(schema))
            .SelectMany(t => t.ForeignKeyConstraints)
            .Where(f => f.ReferencedTableName.Equals(tableName, StringComparison.OrdinalIgnoreCase))
            .ToList();
        foreach (var key in referencing)
        {
            await db.DropForeignKeyConstraintIfExistsAsync(schema, key.TableName, key.ConstraintName);
        }

        await db.DropTableIfExistsAsync(schema, tableName);
        Assert.True(await db.CreateTableIfNotExistsAsync(read));
        foreach (var key in referencing)
        {
            await db.CreateForeignKeyConstraintIfNotExistsAsync(key);
        }

        var after = await GetDefinitionAsync(db, schema, tableName);
        Assert.True(before.SequenceEqual(after), $"{string.Join("\n", before.Except(after))}\n=>\n{string.Join("\n", after.Except(before))}");
        return read;
    }

    /// <summary>
    /// Gets everything that the database itself says about a table, one line for each part.
    /// </summary>
    protected static async Task<List<string>> GetDefinitionAsync(IDbConnection db, string? schema, string tableName)
    {
        switch (db.GetDbProviderType())
        {
            case DbProviderType.MySql:
                var created = await db.QuerySingleAsync<(string, string)>($"SHOW CREATE TABLE `{tableName}`");
                var views = await db.QueryAsync<string>(
                    """
                    SELECT CONCAT('view ', TABLE_NAME, ' ', VIEW_DEFINITION, ' ', CHECK_OPTION, ' ', SECURITY_TYPE)
                    FROM INFORMATION_SCHEMA.VIEWS WHERE TABLE_SCHEMA = DATABASE() AND VIEW_DEFINITION LIKE @pattern
                    """,
                    new { pattern = $"%`{tableName}`%" }
                );
                var triggers = new List<string>();
                foreach (var name in await db.QueryAsync<string>("SELECT TRIGGER_NAME FROM INFORMATION_SCHEMA.TRIGGERS WHERE TRIGGER_SCHEMA = DATABASE() AND EVENT_OBJECT_TABLE = @tableName", new { tableName }))
                {
                    var trigger = (IDictionary<string, object>)await db.QuerySingleAsync($"SHOW CREATE TRIGGER `{name}`");
                    triggers.Add($"trigger {trigger["SQL Original Statement"]}");
                }

                // MySQL 5.7 adds ON UPDATE by itself to the first timestamp column that is created without a default
                return
                [
                    .. created
                        .Item2.Split('\n')
                        .Select(l => l.Trim().TrimEnd(',', ' ').Replace("CHARACTER SET utf8mb4 COLLATE", "COLLATE"))
                        .Select(l => l.Replace(" ON UPDATE CURRENT_TIMESTAMP(6)", string.Empty))
                        .Concat(views)
                        .Concat(triggers)
                        .Order(StringComparer.Ordinal),
                ];
            case DbProviderType.Sqlite:
                // SQLite keeps the text, so a constraint of a column and one of the table look different
                var texts = await db.QueryAsync<string>(
                    "SELECT sql FROM sqlite_schema WHERE tbl_name = @tableName AND sql IS NOT NULL",
                    new { tableName }
                );
                return
                [
                    .. texts
                        .SelectMany(t => t.StartsWith("CREATE TABLE", StringComparison.Ordinal) ? t.Split('\n') : [t])
                        .Select(l => l.Trim().TrimStart(',').Trim())
                        .SelectMany(l =>
                            Regex.Match(l, @"^(""\w+"") (.*) (CONSTRAINT ""\w+"" UNIQUE)$") is { Success: true } m
                                ? new[] { $"{m.Groups[1]} {m.Groups[2]}", $"{m.Groups[3]} ({m.Groups[1]})" }
                                : [l]
                        )
                        .SelectMany(l =>
                            Regex.Match(l, @"^(""\w+"" .*) (CONSTRAINT ""\w+"" CHECK .*)$") is { Success: true } m
                                ? new[] { m.Groups[1].Value, m.Groups[2].Value }
                                : [l]
                        )
                        .Order(StringComparer.Ordinal),
                ];
            case DbProviderType.PostgreSql:
                return
                [
                    .. await db.QueryAsync<string>(
                        """
                        WITH t AS (SELECT c.* FROM pg_class c JOIN pg_namespace n ON n.oid = c.relnamespace
                            WHERE c.relname = @tableName AND n.nspname = @schema)
                        SELECT line FROM (
                            SELECT 'column ' || a.attname || ' ' || format_type(a.atttypid, a.atttypmod) || ' ' || a.attnotnull
                                || ' comment:' || coalesce(col_description(a.attrelid, a.attnum), '') || ' identity:' || a.attidentity::text || coalesce((SELECT s.seqstart || '/' || s.seqincrement || '/' || s.seqmin || '/' || s.seqmax FROM pg_sequence s WHERE s.seqrelid = pg_get_serial_sequence(quote_ident(@schema) || '.' || quote_ident(@tableName), a.attname)::regclass), '') || ' generated:' || a.attgenerated::text || ' default:'
                                || coalesce(pg_get_expr(d.adbin, d.adrelid), '') || ' collation:' || a.attcollation AS line
                            FROM t JOIN pg_attribute a ON a.attrelid = t.oid AND a.attnum > 0 AND NOT a.attisdropped
                                LEFT JOIN pg_attrdef d ON d.adrelid = a.attrelid AND d.adnum = a.attnum
                            UNION ALL SELECT 'constraint ' || c.conname || ' ' || pg_get_constraintdef(c.oid) FROM t JOIN pg_constraint c ON c.conrelid = t.oid
                            UNION ALL SELECT 'index ' || pg_get_indexdef(i.indexrelid) FROM t JOIN pg_index i ON i.indrelid = t.oid
                            UNION ALL SELECT 'policy ' || p.polname || ' ' || p.polcmd::text || ' ' || p.polpermissive || ' ' || p.polroles::text || ' '
                                || coalesce(pg_get_expr(p.polqual, p.polrelid), '') || ' check:' || coalesce(pg_get_expr(p.polwithcheck, p.polrelid), '')
                                FROM t JOIN pg_policy p ON p.polrelid = t.oid
                            UNION ALL SELECT 'trigger ' || pg_get_triggerdef(g.oid) || ' ' || g.tgenabled::text || ' ' || CASE WHEN f.prosrc LIKE '%dapper_matic%' THEN pg_get_functiondef(f.oid) ELSE '' END
                                FROM t JOIN pg_trigger g ON g.tgrelid = t.oid AND NOT g.tgisinternal JOIN pg_proc f ON f.oid = g.tgfoid
                            UNION ALL SELECT 'security ' || t.relrowsecurity || ' ' || t.relforcerowsecurity FROM t
                            UNION ALL SELECT 'grant ' || a.grantee || ' ' || a.privilege_type FROM t CROSS JOIN LATERAL aclexplode(coalesce(t.relacl, acldefault('r', t.relowner))) a
                        ) x ORDER BY line COLLATE "C"
                        """,
                        new { tableName, schema = schema ?? "public" }
                    ),
                ];
            default:
                return
                [
                    .. await db.QueryAsync<string>(
                        """
                        DECLARE @t int = OBJECT_ID(@name);
                        SELECT line FROM (
                            SELECT CONCAT('column ', c.name, ' ', TYPE_NAME(c.user_type_id), ' ', c.max_length, ' ', c.precision, ' ', c.scale, ' null:',
                                c.is_nullable, ' comment:', (SELECT CONVERT(nvarchar(4000), x.value) FROM sys.extended_properties x WHERE x.class = 1 AND x.major_id = c.object_id AND x.minor_id = c.column_id AND x.name = 'MS_Description'), ' identity:', c.is_identity, ' ', (SELECT CONCAT(CONVERT(varchar(40), n.seed_value), '/', CONVERT(varchar(40), n.increment_value)) FROM sys.identity_columns n WHERE n.object_id = c.object_id AND n.column_id = c.column_id), ' computed:', p.definition, p.is_persisted, ' default:', d.name, ' ', d.definition, ' ', c.collation_name COLLATE DATABASE_DEFAULT) AS line
                            FROM sys.columns c LEFT JOIN sys.default_constraints d ON d.object_id = c.default_object_id
                                LEFT JOIN sys.computed_columns p ON p.object_id = c.object_id AND p.column_id = c.column_id WHERE c.object_id = @t
                            UNION ALL SELECT CONCAT('check ', name, ' ', definition) FROM sys.check_constraints WHERE parent_object_id = @t
                            UNION ALL SELECT CONCAT('foreign key ', f.name, ' ', OBJECT_NAME(f.referenced_object_id), ' ', f.delete_referential_action_desc COLLATE DATABASE_DEFAULT, ' ',
                                f.update_referential_action_desc COLLATE DATABASE_DEFAULT, ' ', c.constraint_column_id, ' ', c.parent_column_id, ' ', c.referenced_column_id)
                                FROM sys.foreign_keys f JOIN sys.foreign_key_columns c ON c.constraint_object_id = f.object_id WHERE f.parent_object_id = @t
                            UNION ALL SELECT CONCAT('index ', i.name, ' ', i.type_desc COLLATE DATABASE_DEFAULT, ' unique:', i.is_unique, i.is_unique_constraint, ' key:', i.is_primary_key,
                                ' fill:', i.fill_factor, ' ', i.filter_definition, ' column:', c.key_ordinal, ' ', COL_NAME(@t, c.column_id), ' desc:', c.is_descending_key)
                                FROM sys.indexes i LEFT JOIN sys.index_columns c ON c.object_id = i.object_id AND c.index_id = i.index_id WHERE i.object_id = @t
                            UNION ALL SELECT CONCAT('trigger ', g.name, ' ', g.is_disabled, ' ', g.is_not_for_replication, ' ', m.execute_as_principal_id, ' ', m.definition)
                                FROM sys.triggers g JOIN sys.sql_modules m ON m.object_id = g.object_id WHERE g.parent_id = @t
                            UNION ALL SELECT CONCAT('policy ', s.name, ' ', s.is_enabled, ' ', p.predicate_type_desc COLLATE DATABASE_DEFAULT, ' ', p.operation_desc COLLATE DATABASE_DEFAULT, ' ', p.predicate_definition)
                                FROM sys.security_predicates p JOIN sys.security_policies s ON s.object_id = p.object_id WHERE p.target_object_id = @t
                            UNION ALL SELECT CONCAT('grant ', state_desc COLLATE DATABASE_DEFAULT, ' ', grantee_principal_id, ' ', permission_name COLLATE DATABASE_DEFAULT) FROM sys.database_permissions WHERE class = 1 AND major_id = @t
                        ) x ORDER BY line COLLATE Latin1_General_BIN2
                        """,
                        new { name = $"[{schema ?? "dbo"}].[{tableName}]" }
                    ),
                ];
        }
    }
}

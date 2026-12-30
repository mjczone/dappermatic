using System.Text.Json;
using System.Text.Json.Serialization;
using MJCZone.DapperMatic.Models;
using MJCZone.DapperMatic.Providers.PostgreSql;
using MJCZone.DapperMatic.Providers.SqlServer;

namespace MJCZone.DapperMatic.Tests;

/// <summary>
/// Tests of <see cref="DmTableExtensions.TranslateTo"/> that need no database.
/// </summary>
public class TableTranslationTests
{
    [Theory]
    // Names, words and functions that DapperMatic does not know
    [InlineData(DbProviderType.SqlServer, "[dbo].[is_valid]([s])=(1)")]
    [InlineData(DbProviderType.SqlServer, "[other]>(1)")]
    [InlineData(DbProviderType.PostgreSql, "s ~ '^a'::text")]
    [InlineData(DbProviderType.PostgreSql, "s ~~* 'a%'::text")]
    [InlineData(DbProviderType.PostgreSql, "i IS DISTINCT FROM 1")]
    [InlineData(DbProviderType.MySql, "(`i` <=> 1)")]
    [InlineData(DbProviderType.MySql, "regexp_like(`s`,_utf8mb4'^a')")]
    [InlineData(DbProviderType.Sqlite, "s GLOB 'a*'")]
    [InlineData(DbProviderType.Sqlite, "s = 'a' COLLATE NOCASE")]
    [InlineData(DbProviderType.Sqlite, "i IS 1")]
    // SQL that means something else in another database
    [InlineData(DbProviderType.MySql, "(`i` / 2) > 1")]
    [InlineData(DbProviderType.MySql, "(bit_length(`s`) > 2)")]
    [InlineData(DbProviderType.MySql, "`s` || 'a'")]
    [InlineData(DbProviderType.MySql, "`s` = 'a\\\\b'")]
    [InlineData(DbProviderType.SqlServer, "[s] like '[a-z]%'")]
    [InlineData(DbProviderType.SqlServer, "[s] like 'a!%' escape '!'")]
    [InlineData(DbProviderType.SqlServer, "[s]>(1)")]
    [InlineData(DbProviderType.SqlServer, "datalength([s])>(2)")]
    [InlineData(DbProviderType.SqlServer, "substring([s],(0),(3))='ab'")]
    [InlineData(DbProviderType.SqlServer, "CONVERT([int],[d])>(1)")]
    [InlineData(DbProviderType.SqlServer, "CONVERT([varchar](10),[dt],(120))='a'")]
    [InlineData(DbProviderType.SqlServer, "[dt]>'01/02/2020'")]
    // Not a condition, or not complete
    [InlineData(DbProviderType.Sqlite, "s")]
    [InlineData(DbProviderType.Sqlite, "i >")]
    [InlineData(DbProviderType.Sqlite, "(i > 1")]
    [InlineData(DbProviderType.Sqlite, "i > 1 i")]
    [InlineData(DbProviderType.Sqlite, "i > 1 -- j")]
    [InlineData(DbProviderType.Sqlite, "i > 1 /* j */")]
    [InlineData(DbProviderType.Sqlite, "s = 'a")]
    [InlineData(DbProviderType.Sqlite, "i > 1; DROP TABLE t")]
    public void A_check_that_is_not_certain_is_left_out_and_listed(DbProviderType source, string sql)
    {
        foreach (var target in Enum.GetValues<DbProviderType>().Where(p => p != source && p != DbProviderType.Other))
        {
            var translation = CreateTable(checks: [new DmCheckConstraint(null, "ck", sql)]).TranslateTo(target, source);

            Assert.Empty(translation.Table.CheckConstraints);
            var part = Assert.Single(translation.NotTranslated);
            Assert.Equal(
                (DmSchemaElementType.CheckConstraint, "ck", sql, true),
                (part.ElementType, part.Name, part.Sql, part.IsLeftOut)
            );
            Assert.NotEmpty(part.Reason);
        }
    }

    [Theory]
    [InlineData("[i]>(1)", "\"i\" > 1")]
    [InlineData("[s]=N'é'", "\"s\" = 'é'")]
    [InlineData("[b]=(0)", "\"b\" = false")]
    [InlineData("([i]=(2) OR [i]=(1)) AND [j]>(0)", "\"i\" IN (2, 1) AND \"j\" > 0")]
    [InlineData("(([i]+[j])*(2))>(3)", "((\"i\" + \"j\") * 2) > 3")]
    [InlineData("[d]>(9999999999.)", "\"d\" > 9999999999")]
    [InlineData("isnull([s],'')<>''", "COALESCE(\"s\", '') <> ''")]
    [InlineData("concat([s],'x')<>'x'", "(COALESCE(\"s\", '') || 'x') <> 'x'")]
    public void Sql_server_checks_become_postgresql(string sql, string expected)
    {
        var translation = CreateTable(checks: [new DmCheckConstraint(null, "ck", sql)])
            .TranslateTo(DbProviderType.PostgreSql, DbProviderType.SqlServer);

        Assert.Empty(translation.NotTranslated);
        Assert.Equal(expected, Assert.Single(translation.Table.CheckConstraints).Expression);
    }

    [Theory]
    [InlineData("s ~~ 'a[b%'::text", "[s] LIKE 'a[[]b%'")]
    [InlineData("s = 'é'::text", "[s] = N'é'")]
    [InlineData("dt > '2020-01-01 10:00:00'::timestamp without time zone", "[dt] > '2020-01-01T10:00:00'")]
    [InlineData("b AND NOT b", "[b] = 1 AND NOT ([b] = 1)")]
    [InlineData(
        "CASE WHEN b THEN i > 1 ELSE b END",
        "(CASE WHEN [b] = 1 THEN CAST(CASE WHEN [i] > 1 THEN 1 WHEN NOT ([i] > 1) THEN 0 END AS bit) ELSE [b] END) = 1"
    )]
    public void Postgresql_checks_become_sql_server(string sql, string expected)
    {
        var translation = CreateTable(checks: [new DmCheckConstraint(null, "ck", sql)])
            .TranslateTo(DbProviderType.SqlServer, DbProviderType.PostgreSql);

        Assert.Empty(translation.NotTranslated);
        Assert.Equal(expected, Assert.Single(translation.Table.CheckConstraints).Expression);
    }

    [Fact]
    public void A_check_that_changes_is_left_out_where_the_database_refuses_it()
    {
        var table = CreateTable(checks: [new DmCheckConstraint(null, "ck", "dt < now()")]);

        Assert.Equal(
            "[dt] < SYSDATETIME()",
            table.TranslateTo(DbProviderType.SqlServer, DbProviderType.PostgreSql).Table.CheckConstraints[0].Expression
        );
        foreach (var target in new[] { DbProviderType.MySql, DbProviderType.Sqlite })
        {
            var translation = table.TranslateTo(target, DbProviderType.PostgreSql);
            Assert.Empty(translation.Table.CheckConstraints);
            Assert.Single(translation.NotTranslated);
        }
    }

    [Fact]
    public void Translating_does_not_change_the_table()
    {
        var table = CreateTable(checks: [new DmCheckConstraint("i", "ck", "[i]>(1)")]);
        table.Columns[0].CheckExpression = "[i]>(1)";
        table.Indexes.Add(
            new DmIndex("ix_s", [new DmOrderedColumn("s")]) { TableName = "t", Condition = "[s] IS NOT NULL" }
        );
        var before = DmTableFingerprint.GetCanonicalForm(table);

        foreach (var target in Enum.GetValues<DbProviderType>().Where(p => p != DbProviderType.Other))
        {
            var copy = table.TranslateTo(target, DbProviderType.SqlServer).Table;
            copy.Columns[0].ColumnName = "changed";
            copy.Indexes[0].IndexName = "changed";
            copy.CheckConstraints[0].Expression = "changed";
        }

        Assert.Equal(before, DmTableFingerprint.GetCanonicalForm(table));
    }

    [Fact]
    public void The_source_is_needed_when_the_columns_do_not_tell_it()
    {
        var table = CreateTable();
        Assert.Throws<ArgumentException>(() => table.TranslateTo(DbProviderType.Sqlite));

        table.Columns[0].SetProviderDataType(DbProviderType.SqlServer, "int");
        Assert.Empty(table.TranslateTo(DbProviderType.Sqlite).Table.Columns[0].ProviderDataTypes);
    }

    [Fact]
    public void Default_schemas_and_actions_follow_the_other_database()
    {
        var table = CreateTable("public");
        table.ForeignKeyConstraints.Add(
            new DmForeignKeyConstraint(
                "fk",
                [new DmOrderedColumn("i")],
                "p",
                [new DmOrderedColumn("id")],
                DmForeignKeyAction.Restrict
            )
            {
                TableName = "t",
                ReferencedSchemaName = "public",
            }
        );

        var copy = table.TranslateTo(DbProviderType.SqlServer, DbProviderType.PostgreSql).Table;
        Assert.Null(copy.SchemaName);
        Assert.Equal(string.Empty, copy.ForeignKeyConstraints[0].ReferencedSchemaName);
        Assert.Equal(DmForeignKeyAction.NoAction, copy.ForeignKeyConstraints[0].OnDelete);

        table.SchemaName = "app";
        Assert.Equal("app", table.TranslateTo(DbProviderType.SqlServer, DbProviderType.PostgreSql).Table.SchemaName);
    }

    [Fact]
    public void A_left_out_generated_column_takes_what_uses_it_along()
    {
        var table = CreateTable(
            checks: [new DmCheckConstraint(null, "ck_c", "c > 1"), new DmCheckConstraint(null, "ck_i", "i > 1")]
        );
        table.Columns.Add(new DmColumn("c", typeof(int)) { GeneratedExpression = "hashtext(s)", IsUnique = true });
        table.UniqueConstraints.Add(new DmUniqueConstraint("uc_c", [new DmOrderedColumn("c")]) { TableName = "t" });
        table.Indexes.Add(
            new DmIndex("ix_c", [new DmOrderedColumn("i"), new DmOrderedColumn("c")]) { TableName = "t" }
        );

        var translation = table.TranslateTo(DbProviderType.MySql, DbProviderType.PostgreSql);

        Assert.DoesNotContain(translation.Table.Columns, c => c.ColumnName == "c");
        Assert.Equal("ck_i", Assert.Single(translation.Table.CheckConstraints).ConstraintName);
        Assert.Empty(translation.Table.UniqueConstraints);
        Assert.Empty(translation.Table.Indexes);
        Assert.Equal(["c", "ck_c", "uc_c", "ix_c"], translation.NotTranslated.Select(p => p.Name));
        Assert.All(translation.NotTranslated, p => Assert.True(p.IsLeftOut));
    }

    [Fact]
    public void Keys_on_texts_without_a_limit_are_left_out_where_they_are_not_allowed()
    {
        var table = new DmTable(
            null,
            "t",
            [
                new DmColumn("id", typeof(string), length: -1) { IsPrimaryKey = true },
                new DmColumn("name", typeof(string), length: -1) { IsUnique = true, IsIndexed = true },
            ],
            new DmPrimaryKeyConstraint("pk_t", [new DmOrderedColumn("id")]),
            uniqueConstraints: [new DmUniqueConstraint("uc_name", [new DmOrderedColumn("name")])],
            indexes: [new DmIndex("ix_name", [new DmOrderedColumn("name")])]
        );

        Assert.Empty(table.TranslateTo(DbProviderType.PostgreSql, DbProviderType.Sqlite).NotTranslated);
        foreach (var target in new[] { DbProviderType.SqlServer, DbProviderType.MySql })
        {
            var translation = table.TranslateTo(target, DbProviderType.Sqlite);
            Assert.Equal(["pk_t", "uc_name", "ix_name"], translation.NotTranslated.Select(p => p.Name));
            Assert.Null(translation.Table.PrimaryKeyConstraint);
            Assert.DoesNotContain(translation.Table.Columns, c => c.IsPrimaryKey || c.IsUnique || c.IsIndexed);
        }
    }

    [Fact]
    public void Indexes_follow_what_the_other_database_can_do()
    {
        var table = CreateTable();
        table.Indexes =
        [
            new DmIndex("ix_filtered", [new DmOrderedColumn("i")]) { TableName = "t", Condition = "b AND i > 5" },
            new DmIndex("ux_filtered", [new DmOrderedColumn("j")], isUnique: true)
            {
                TableName = "t",
                Condition = "s IS NOT NULL",
            },
            new DmIndex("ix_lower", [DmOrderedColumn.FromExpression("lower(s)")]) { TableName = "t" },
            new DmIndex("ix_included", [new DmOrderedColumn("i")]) { TableName = "t", IncludedColumns = ["s"] },
            new DmPostgreSqlIndex("ix_gin", [new DmOrderedColumn("s")]) { TableName = "t", Method = "gin" },
        ];

        var sqlServer = table.TranslateTo(DbProviderType.SqlServer, DbProviderType.PostgreSql);
        Assert.Equal(["ix_filtered", "ux_filtered", "ix_included"], sqlServer.Table.Indexes.Select(i => i.IndexName));
        Assert.Equal("[b] = 1 AND [i] > 5", sqlServer.Table.Indexes[0].Condition);
        Assert.Equal(["ix_lower", "ix_gin"], sqlServer.NotTranslated.Select(p => p.Name));

        var mySql = table.TranslateTo(DbProviderType.MySql, DbProviderType.PostgreSql);
        Assert.Equal(["ix_filtered", "ix_lower", "ix_included"], mySql.Table.Indexes.Select(i => i.IndexName));
        Assert.Equal("(LOWER(`s`))", mySql.Table.Indexes[1].Columns[0].Expression);
        Assert.Equal(
            [("ix_filtered", false), ("ux_filtered", true), ("ix_included", false), ("ix_gin", true)],
            mySql.NotTranslated.Select(p => (p.Name, p.IsLeftOut))
        );

        var sqlite = table.TranslateTo(DbProviderType.Sqlite, DbProviderType.PostgreSql);
        Assert.Equal(
            ["ix_filtered", "ux_filtered", "ix_lower", "ix_included"],
            sqlite.Table.Indexes.Select(i => i.IndexName)
        );
    }

    [Fact]
    public void Types_and_elements_of_one_database_are_listed()
    {
        var table = CreateTable();
        table.Columns[0].SetProviderDataType(DbProviderType.SqlServer, "rowversion");
        table.Columns[1].SetProviderDataType(DbProviderType.SqlServer, "[app].[Money]");
        table.ProviderElements.Add(new DmSqlServerPolicy("only_own", filter: "[i]=(1)"));

        var translation = table.TranslateTo(DbProviderType.PostgreSql);

        Assert.Equal(["i", "j", "only_own"], translation.NotTranslated.Select(p => p.Name));
        Assert.Equal([false, false, true], translation.NotTranslated.Select(p => p.IsLeftOut));
        Assert.Empty(translation.Table.ProviderElements);
        Assert.Equal(table.Columns.Count, translation.Table.Columns.Count);
    }

    [Fact]
    public void Collations_are_listed_unless_the_other_database_has_one()
    {
        var table = CreateTable();
        table.Columns[4].SetCollation(DbProviderType.SqlServer, "Latin1_General_BIN2");

        var translation = table.TranslateTo(DbProviderType.PostgreSql, DbProviderType.SqlServer);

        var part = Assert.Single(translation.NotTranslated);
        Assert.Equal((table.Columns[4].ColumnName, "COLLATE Latin1_General_BIN2", false), (part.Name, part.Sql, part.IsLeftOut));
        Assert.Empty(translation.Table.Columns[4].Collations);

        table.Columns[4].SetCollation(DbProviderType.PostgreSql, "C");
        translation = table.TranslateTo(DbProviderType.PostgreSql, DbProviderType.SqlServer);
        Assert.Empty(translation.NotTranslated);
        Assert.Equal("C", translation.Table.Columns[4].GetCollation(DbProviderType.PostgreSql));
        Assert.Equal(2, table.Columns[4].Collations.Count);
    }

    [Fact]
    public void Comments_go_along_where_the_other_database_keeps_them()
    {
        var table = new DmTable(
            null,
            "t",
            [new DmColumn("a", typeof(int)) { Comment = "short" }, new DmColumn("b", typeof(int)) { Comment = new string('x', 1025) }]
        )
        {
            Comment = "table",
        };

        Assert.Empty(table.TranslateTo(DbProviderType.SqlServer, DbProviderType.PostgreSql).NotTranslated);
        var mySql = table.TranslateTo(DbProviderType.MySql, DbProviderType.PostgreSql);
        Assert.Equal("b", mySql.NotTranslated.Single().Name);
        Assert.Equal(("table", "short", null), (mySql.Table.Comment, mySql.Table.Columns[0].Comment, mySql.Table.Columns[1].Comment));
        var sqlite = table.TranslateTo(DbProviderType.Sqlite, DbProviderType.PostgreSql);
        Assert.Equal(["t", "a", "b"], sqlite.NotTranslated.Select(p => p.Name));
        Assert.Null(sqlite.Table.Comment);
    }

    [Fact]
    public void Auto_increment_follows_what_the_other_database_can_do()
    {
        DmTable Create(long? start, long? step, bool isKey = true) =>
            new(
                null,
                "t",
                [
                    new DmColumn("id", typeof(int), isPrimaryKey: isKey, isAutoIncrement: true) { AutoIncrementStart = start, AutoIncrementStep = step },
                    new DmColumn("other", typeof(int), isPrimaryKey: !isKey),
                ]
            );

        var same = Create(-5, 10).TranslateTo(DbProviderType.PostgreSql, DbProviderType.SqlServer);
        Assert.Empty(same.NotTranslated);
        Assert.Equal((-5L, 10L), (same.Table.Columns[0].AutoIncrementStart, same.Table.Columns[0].AutoIncrementStep));

        var mySql = Create(-5, 10).TranslateTo(DbProviderType.MySql, DbProviderType.SqlServer);
        Assert.Equal(["START WITH -5", "INCREMENT BY 10"], mySql.NotTranslated.Select(p => p.Sql));
        Assert.True(mySql.Table.Columns[0].IsAutoIncrement);
        Assert.Null(mySql.Table.Columns[0].AutoIncrementStart);

        foreach (var target in new[] { DbProviderType.MySql, DbProviderType.Sqlite })
        {
            var ordinary = Create(5, null, isKey: false).TranslateTo(target, DbProviderType.SqlServer);
            Assert.Equal(("id", "AUTO_INCREMENT", false), (ordinary.NotTranslated.Single().Name, ordinary.NotTranslated.Single().Sql, ordinary.NotTranslated.Single().IsLeftOut));
            Assert.False(ordinary.Table.Columns[0].IsAutoIncrement);
            Assert.Null(ordinary.Table.Columns[0].AutoIncrementStart);
        }
    }

    [Fact]
    public void A_table_keeps_its_types_in_json()
    {
        var table = CreateTable();
        table.Columns[4].SetCollation(DbProviderType.Sqlite, "NOCASE");
        table.Columns[4].SetProviderDataType(DbProviderType.SqlServer, "varchar(50)");
        var options = new JsonSerializerOptions { Converters = { new TypeConverter() } };

        var copy = JsonSerializer.Deserialize<DmTable>(JsonSerializer.Serialize(table, options), options)!;

        Assert.Equal("varchar(50)", copy.Columns[4].GetProviderDataType(DbProviderType.SqlServer));
        Assert.Equal("NOCASE", copy.Columns[4].GetCollation(DbProviderType.Sqlite));
        Assert.Equal(DmTableFingerprint.Compute(table), DmTableFingerprint.Compute(copy));
        Assert.Empty(copy.TranslateTo(DbProviderType.Sqlite).NotTranslated);
    }

    // As in the guide
    private sealed class TypeConverter : JsonConverter<Type>
    {
        public override Type? Read(ref Utf8JsonReader reader, Type type, JsonSerializerOptions options) =>
            Type.GetType(reader.GetString()!);

        public override void Write(Utf8JsonWriter writer, Type value, JsonSerializerOptions options) =>
            writer.WriteStringValue(value.AssemblyQualifiedName);
    }

    private static DmTable CreateTable(string? schemaName = null, DmCheckConstraint[]? checks = null) =>
        new(
            schemaName,
            "t",
            [
                new DmColumn("i", typeof(int)),
                new DmColumn("j", typeof(int)),
                new DmColumn("d", typeof(decimal), precision: 10, scale: 2),
                new DmColumn("b", typeof(bool)),
                new DmColumn("s", typeof(string), length: 50),
                new DmColumn("dt", typeof(DateTime)),
            ],
            checkConstraints: checks
        );

    private static DmTableTranslation TranslateColumn(
        DbProviderType source,
        DbProviderType target,
        string type,
        Type dotnetType,
        int? length = null
    ) =>
        new DmTable(
            null,
            "t",
            [new DmColumn("c", dotnetType, new Dictionary<DbProviderType, string> { [source] = type }, length: length)]
        ).TranslateTo(target, source);

    [Theory]
    [InlineData(DbProviderType.PostgreSql, DbProviderType.MySql, "numeric", typeof(decimal), 1)]
    [InlineData(DbProviderType.PostgreSql, DbProviderType.MySql, "numeric(10,2)", typeof(decimal), 0)]
    [InlineData(DbProviderType.Sqlite, DbProviderType.MySql, "decimal", typeof(decimal), 1)]
    [InlineData(DbProviderType.MySql, DbProviderType.PostgreSql, "enum('a','b')", typeof(string), 1)]
    [InlineData(DbProviderType.MySql, DbProviderType.PostgreSql, "set('a','b')", typeof(string), 1)]
    public void Types_that_do_more_are_listed(DbProviderType source, DbProviderType target, string type, Type dotnetType, int count)
    {
        var parts = TranslateColumn(source, target, type, dotnetType).NotTranslated;
        Assert.Equal(count, parts.Count);
        Assert.All(parts, p => Assert.Equal(("c", type, false), (p.Name, p.Sql, p.IsLeftOut)));
    }

    [Fact]
    public void Texts_and_keys_that_mysql_refuses_are_changed()
    {
        var text = TranslateColumn(DbProviderType.PostgreSql, DbProviderType.MySql, "varchar(20000)", typeof(string), 20000);
        Assert.Equal(-1, text.Table.Columns[0].Length);

        DmTable Table(int length) =>
            new(
                null,
                "t",
                [new DmColumn("c", typeof(string), length: length, isUnique: true)],
                uniqueConstraints: [new DmUniqueConstraint("u", [new("c")])]
            );
        Assert.Single(Table(768).TranslateTo(DbProviderType.MySql, DbProviderType.PostgreSql).Table.UniqueConstraints);
        var longKey = Table(1000).TranslateTo(DbProviderType.MySql, DbProviderType.PostgreSql);
        Assert.Empty(longKey.Table.UniqueConstraints);
        Assert.False(longKey.Table.Columns[0].IsUnique);
        Assert.Contains("3072", Assert.Single(longKey.NotTranslated).Reason);
    }

    [Fact]
    public void Long_names_get_shorter()
    {
        var (a, b) = (new string('a', 90) + "1", new string('a', 90) + "2");
        var table = new DmTable(
            null,
            "t",
            [new DmColumn("c", typeof(int))],
            uniqueConstraints: [new DmUniqueConstraint(a, [new("c")]), new DmUniqueConstraint(b, [new("c")])]
        );
        foreach (var (target, limit) in new[] { (DbProviderType.PostgreSql, 63), (DbProviderType.MySql, 64) })
        {
            var translation = table.TranslateTo(target, DbProviderType.SqlServer);
            var names = translation.Table.UniqueConstraints.Select(c => c.ConstraintName).ToList();
            Assert.Equal(2, names.Distinct().Count());
            Assert.All(names, n => Assert.Equal(limit, n.Length));
            Assert.Equal([a, b], translation.NotTranslated.Select(p => p.Name));
            Assert.Contains(names[0], translation.NotTranslated[0].Reason);
        }

        Assert.Empty(table.TranslateTo(DbProviderType.Sqlite, DbProviderType.SqlServer).NotTranslated);
        Assert.Equal(a, table.UniqueConstraints[0].ConstraintName);
    }

    [Fact]
    public void Unique_keys_keep_their_rule_about_null()
    {
        DmTable Table(DmIndex? index = null) =>
            new(
                null,
                "t",
                [
                    new DmColumn("a", typeof(int), isNullable: true, isUnique: true),
                    new DmColumn("b", typeof(int)),
                ],
                uniqueConstraints: index is null ? [new DmUniqueConstraint("u", [new("a")])] : [],
                indexes: index is null ? [] : [index]
            );

        var toSqlServer = Table().TranslateTo(DbProviderType.SqlServer, DbProviderType.PostgreSql);
        Assert.Empty(toSqlServer.Table.UniqueConstraints);
        Assert.False(toSqlServer.Table.Columns[0].IsUnique);
        var index = Assert.Single(toSqlServer.Table.Indexes);
        Assert.Equal(("u", true, "[a] IS NOT NULL"), (index.IndexName, index.IsUnique, index.Condition));
        Assert.False(Assert.Single(toSqlServer.NotTranslated).IsLeftOut);

        // Back again, the condition says it all
        var back = toSqlServer.Table.TranslateTo(DbProviderType.PostgreSql, DbProviderType.SqlServer);
        Assert.Empty(back.NotTranslated);
        Assert.Equal("\"a\" IS NOT NULL", back.Table.Indexes.Single().Condition);

        var conditional = Table(new DmIndex("x", [new("a")], isUnique: true) { Condition = "b > 1" })
            .TranslateTo(DbProviderType.SqlServer, DbProviderType.PostgreSql);
        Assert.Equal("[b] > 1 AND [a] IS NOT NULL", conditional.Table.Indexes.Single().Condition);
        Assert.False(conditional.Table.Columns[0].IsUnique);

        var fromSqlServer = Table().TranslateTo(DbProviderType.MySql, DbProviderType.SqlServer);
        Assert.Single(fromSqlServer.Table.UniqueConstraints);
        Assert.Contains("several rows with NULL", Assert.Single(fromSqlServer.NotTranslated).Reason);
        Assert.Empty(Table().TranslateTo(DbProviderType.MySql, DbProviderType.PostgreSql).NotTranslated);
    }

    [Fact]
    public void Generated_columns_that_use_others_are_translated_where_they_can_be()
    {
        DmTable Table(string first) =>
            new(
                null,
                "t",
                [
                    new DmColumn("a", typeof(int)),
                    new DmColumn("b", typeof(int), isNullable: true) { GeneratedExpression = first },
                    new DmColumn("c", typeof(int), isNullable: true) { GeneratedExpression = "b + 1" },
                ]
            );

        foreach (var target in new[] { DbProviderType.PostgreSql, DbProviderType.SqlServer })
        {
            var translation = Table("a * 2").TranslateTo(target, DbProviderType.Sqlite);
            Assert.Equal(["a", "b"], translation.Table.Columns.Select(c => c.ColumnName));
            Assert.Contains("'b'", Assert.Single(translation.NotTranslated).Reason);
        }

        Assert.Equal(3, Table("a * 2").TranslateTo(DbProviderType.MySql, DbProviderType.Sqlite).Table.Columns.Count);
        var without = Table("own(a)").TranslateTo(DbProviderType.MySql, DbProviderType.Sqlite);
        Assert.Equal("a", Assert.Single(without.Table.Columns).ColumnName);
        Assert.Equal(["b", "c"], without.NotTranslated.Select(p => p.Name));
    }

    [Theory]
    [InlineData(DbProviderType.Sqlite, DbProviderType.PostgreSql, "s LIKE 'a%'", false)]
    [InlineData(DbProviderType.PostgreSql, DbProviderType.Sqlite, "s LIKE 'a%'", false)]
    [InlineData(DbProviderType.PostgreSql, DbProviderType.Sqlite, "s LIKE '1%'", true)]
    [InlineData(DbProviderType.PostgreSql, DbProviderType.MySql, "s LIKE 'a%'", true)]
    [InlineData(DbProviderType.SqlServer, DbProviderType.PostgreSql, "isnull([v3],'unknown')='x'", false)]
    [InlineData(DbProviderType.SqlServer, DbProviderType.PostgreSql, "isnull([v3],'abc')='x'", true)]
    [InlineData(DbProviderType.SqlServer, DbProviderType.PostgreSql, "isnull([m],(0.005))>(1)", false)]
    [InlineData(DbProviderType.SqlServer, DbProviderType.PostgreSql, "isnull([m],(0.00))>(1)", true)]
    [InlineData(DbProviderType.MySql, DbProviderType.PostgreSql, "(`u` DIV 1000) > 1", false)]
    [InlineData(DbProviderType.MySql, DbProviderType.PostgreSql, "(`i` DIV 1000) > 1", true)]
    [InlineData(DbProviderType.Sqlite, DbProviderType.PostgreSql, "m / n >= 1.5", false)]
    [InlineData(DbProviderType.Sqlite, DbProviderType.PostgreSql, "m / 2 >= 1.5", false)]
    [InlineData(DbProviderType.Sqlite, DbProviderType.PostgreSql, "m / 2.0 >= 1.5", true)]
    [InlineData(DbProviderType.Sqlite, DbProviderType.PostgreSql, "i / 2 >= 1", true)]
    public void Checks_that_mean_something_else_are_left_out(
        DbProviderType source,
        DbProviderType target,
        string sql,
        bool isTranslated
    )
    {
        var table = new DmTable(
            null,
            "t",
            [
                new DmColumn("i", typeof(int)),
                new DmColumn("u", typeof(ulong)),
                new DmColumn("m", typeof(decimal), precision: 10, scale: 2),
                new DmColumn("n", typeof(decimal), precision: 10, scale: 2),
                new DmColumn("s", typeof(string), length: 50),
                new DmColumn("v3", typeof(string), length: 3),
            ],
            checkConstraints: [new DmCheckConstraint(null, "ck", sql)]
        );
        var translation = table.TranslateTo(target, source);
        Assert.Equal(isTranslated ? 1 : 0, translation.Table.CheckConstraints.Count);
        Assert.Equal(isTranslated ? 0 : 1, translation.NotTranslated.Count);
    }

    [Fact]
    public void A_table_with_a_policy_goes_through_json()
    {
        var table = new DmTable(null, "t", [new DmColumn("a", typeof(int))]);
        table.ProviderElements.Add(new DmSqlServerNonclusteredPrimaryKey());
        var options = new JsonSerializerOptions { Converters = { new TypeConverter() } };
        var copy = JsonSerializer.Deserialize<DmTable>(JsonSerializer.Serialize(table, options), options)!;
        Assert.Equal("a", copy.Columns.Single().ColumnName);
        Assert.Empty(copy.ProviderElements);
    }

    [Fact]
    public void A_foreign_key_to_a_unique_index_is_left_out()
    {
        var table = new DmTable(
            null,
            "t",
            [
                new DmColumn("code", typeof(int), isNullable: true),
                new DmColumn("parent", typeof(int), isNullable: true),
            ],
            uniqueConstraints: [new DmUniqueConstraint("uq", [new("code")])],
            foreignKeyConstraints: [new DmForeignKeyConstraint("fk", [new("parent")], "t", [new("code")])]
        );
        var translation = table.TranslateTo(DbProviderType.SqlServer, DbProviderType.PostgreSql);
        Assert.Empty(translation.Table.ForeignKeyConstraints);
        Assert.Equal("fk", Assert.Single(translation.NotTranslated, p => p.IsLeftOut).Name);
        Assert.Single(table.TranslateTo(DbProviderType.Sqlite, DbProviderType.PostgreSql).Table.ForeignKeyConstraints);
    }

    [Fact]
    public void A_limit_that_a_database_does_not_have_is_listed()
    {
        var table = new DmTable(null, "t", [new DmColumn("s", typeof(string), length: 20000)]);
        var translation = table.TranslateTo(DbProviderType.MySql, DbProviderType.PostgreSql);
        Assert.False(Assert.Single(translation.NotTranslated).IsLeftOut);
    }
}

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
}

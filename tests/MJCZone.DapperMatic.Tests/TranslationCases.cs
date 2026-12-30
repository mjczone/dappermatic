namespace MJCZone.DapperMatic.Tests;

/// <summary>
/// The SQL that the tests translate between databases. Each case has the SQL that creates it on SQL Server, PostgreSQL, MySQL
/// (MariaDB too) and SQLite, and the text that SQL Server 2022, PostgreSQL 17, MySQL 8.4, MariaDB 11.4 and SQLite give back.
/// </summary>
public static class TranslationCases
{
    public static readonly string[] Columns =
    [
        "i int, j int, d decimal(10,2), f float, b bit, s nvarchar(50), s2 varchar(50), dt datetime2, dd date",
        "i int, j int, d numeric(10,2), f double precision, b boolean, s varchar(50), s2 text, dt timestamp, dd date",
        "i int, j int, d decimal(10,2), f double, b tinyint(1), s varchar(50), s2 varchar(50), dt datetime(6), dd date",
        "i int, j int, d decimal(10,2), f double, b boolean, s varchar(50), s2 text, dt datetime, dd date",
    ];

    /// <summary>Check constraints, with a row that they accept and one that they refuse.</summary>
    public static readonly TranslationCase[] Checks =
    [
        new(
            "not equal",
            ["s <> 'x'", "s <> 'x'", "s <> 'x'", "s <> 'x'"],
            ["([s]<>'x')", "s::text <> 'x'::text", "(`s` <> _utf8mb4'x')", "`s` <> 'x'", "s <> 'x'"]
        )
        {
            Accepted = "s='y'",
            Refused = "s='x'",
        },
        new(
            "quote in text",
            ["s2 = 'it''s'", "s2 = 'it''s'", "s2 = 'it''s'", "s2 = 'it''s'"],
            ["([s2]='it''s')", "s2 = 'it''s'::text", "(`s2` = _utf8mb4'it\\'s')", "`s2` = 'it\\'s'", "s2 = 'it''s'"]
        )
        {
            Accepted = "s2='it''s'",
            Refused = "s2='its'",
        },
        new(
            "list of texts",
            ["s IN ('x','y')", "s IN ('x','y')", "s IN ('x','y')", "s IN ('x','y')"],
            [
                "([s]='y' OR [s]='x')",
                "s::text = ANY (ARRAY['x'::character varying, 'y'::character varying]::text[])",
                "(`s` in (_utf8mb4'x',_utf8mb4'y'))",
                "`s` in ('x','y')",
                "s IN ('x','y')",
            ]
        )
        {
            Accepted = "s='y'",
            Refused = "s='z'",
        },
        new(
            "not in list",
            ["s NOT IN ('x','y')", "s NOT IN ('x','y')", "s NOT IN ('x','y')", "s NOT IN ('x','y')"],
            [
                "(NOT ([s]='y' OR [s]='x'))",
                "s::text <> ALL (ARRAY['x'::character varying, 'y'::character varying]::text[])",
                "(`s` not in (_utf8mb4'x',_utf8mb4'y'))",
                "`s` not in ('x','y')",
                "s NOT IN ('x','y')",
            ]
        )
        {
            Accepted = "s='z'",
            Refused = "s='y'",
        },
        new(
            "list of numbers",
            ["i IN (1,2)", "i IN (1,2)", "i IN (1,2)", "i IN (1,2)"],
            ["([i]=(2) OR [i]=(1))", "i = ANY (ARRAY[1, 2])", "(`i` in (1,2))", "`i` in (1,2)", "i IN (1,2)"]
        )
        {
            Accepted = "i=2",
            Refused = "i=3",
        },
        new(
            "between",
            ["i BETWEEN 1 AND 5", "i BETWEEN 1 AND 5", "i BETWEEN 1 AND 5", "i BETWEEN 1 AND 5"],
            [
                "([i]>=(1) AND [i]<=(5))",
                "i >= 1 AND i <= 5",
                "(`i` between 1 and 5)",
                "`i` between 1 and 5",
                "i BETWEEN 1 AND 5",
            ]
        )
        {
            Accepted = "i=5",
            Refused = "i=6",
        },
        new(
            "not between",
            ["i NOT BETWEEN 1 AND 5", "i NOT BETWEEN 1 AND 5", "i NOT BETWEEN 1 AND 5", "i NOT BETWEEN 1 AND 5"],
            [
                "(NOT ([i]>=(1) AND [i]<=(5)))",
                "i < 1 OR i > 5",
                "(`i` not between 1 and 5)",
                "`i` not between 1 and 5",
                "i NOT BETWEEN 1 AND 5",
            ]
        )
        {
            Accepted = "i=6",
            Refused = "i=5",
        },
        new(
            "negative number",
            ["i > -10", "i > -10", "i > -10", "i > -10"],
            ["([i]>(-10))", "i > '-10'::integer", "(`i` > -(10))", "`i` > -10", "i > -10"]
        )
        {
            Accepted = "i=-9",
            Refused = "i=-10",
        },
        new(
            "two columns",
            ["i <> j", "i <> j", "i <> j", "i <> j"],
            ["([i]<>[j])", "i <> j", "(`i` <> `j`)", "`i` <> `j`", "i <> j"]
        )
        {
            Accepted = "i=1,j=2",
            Refused = "i=1,j=1",
        },
        new(
            "decimal and whole number",
            ["d > 0", "d > 0", "d > 0", "d > 0"],
            ["([d]>(0))", "d > 0::numeric", "(`d` > 0)", "`d` > 0", "d > 0"]
        )
        {
            Accepted = "d=0.01",
            Refused = "d=0",
        },
        new(
            "decimal",
            ["d >= 1.5", "d >= 1.5", "d >= 1.5", "d >= 1.5"],
            ["([d]>=(1.5))", "d >= 1.5", "(`d` >= 1.5)", "`d` >= 1.5", "d >= 1.5"]
        )
        {
            Accepted = "d=1.5",
            Refused = "d=1.49",
        },
        new(
            "floating point",
            ["f < 2.5", "f < 2.5", "f < 2.5", "f < 2.5"],
            ["([f]<(2.5))", "f < 2.5::double precision", "(`f` < 2.5)", "`f` < 2.5", "f < 2.5"]
        )
        {
            Accepted = "f=2.4",
            Refused = "f=2.5",
        },
        new(
            "and with or",
            [
                "i > 0 AND (j < 5 OR s IS NULL)",
                "i > 0 AND (j < 5 OR s IS NULL)",
                "i > 0 AND (j < 5 OR s IS NULL)",
                "i > 0 AND (j < 5 OR s IS NULL)",
            ],
            [
                "([i]>(0) AND ([j]<(5) OR [s] IS NULL))",
                "i > 0 AND (j < 5 OR s IS NULL)",
                "((`i` > 0) and ((`j` < 5) or (`s` is null)))",
                "`i` > 0 and (`j` < 5 or `s` is null)",
                "i > 0 AND (j < 5 OR s IS NULL)",
            ]
        )
        {
            Accepted = "i=1,j=9",
            Refused = "i=1,j=9,s='a'",
        },
        new(
            "or with and",
            [
                "i > 5 OR (j > 5 AND s = 'a')",
                "i > 5 OR (j > 5 AND s = 'a')",
                "i > 5 OR (j > 5 AND s = 'a')",
                "i > 5 OR (j > 5 AND s = 'a')",
            ],
            [
                "([i]>(5) OR [j]>(5) AND [s]='a')",
                "i > 5 OR j > 5 AND s::text = 'a'::text",
                "((`i` > 5) or ((`j` > 5) and (`s` = _utf8mb4'a')))",
                "`i` > 5 or `j` > 5 and `s` = 'a'",
                "i > 5 OR (j > 5 AND s = 'a')",
            ]
        )
        {
            Accepted = "i=0,j=6,s='a'",
            Refused = "i=0,j=6,s='b'",
        },
        new(
            "not",
            ["NOT (i = 1)", "NOT (i = 1)", "NOT (i = 1)", "NOT (i = 1)"],
            ["(NOT [i]=(1))", "NOT i = 1", "(`i` <> 1)", "`i` <> 1", "NOT (i = 1)"]
        )
        {
            Accepted = "i=2",
            Refused = "i=1",
        },
        new(
            "not null",
            ["s IS NOT NULL", "s IS NOT NULL", "s IS NOT NULL", "s IS NOT NULL"],
            ["([s] IS NOT NULL)", "s IS NOT NULL", "(`s` is not null)", "`s` is not null", "s IS NOT NULL"]
        )
        {
            Accepted = "s='a'",
            Refused = "i=1",
        },
        new(
            "like",
            ["s LIKE '1%'", "s LIKE '1%'", "s LIKE '1%'", "s LIKE '1%'"],
            ["([s] like '1%')", "s::text ~~ '1%'::text", "(`s` like _utf8mb4'1%')", "`s` like '1%'", "s LIKE '1%'"]
        )
        {
            Accepted = "s='12'",
            Refused = "s='21'",
        },
        new(
            "not like",
            ["s NOT LIKE '%@%'", "s NOT LIKE '%@%'", "s NOT LIKE '%@%'", "s NOT LIKE '%@%'"],
            [
                "(NOT [s] like '%@%')",
                "s::text !~~ '%@%'::text",
                "(not((`s` like _utf8mb4'%@%')))",
                "`s`  not like '%@%'",
                "s NOT LIKE '%@%'",
            ]
        )
        {
            Accepted = "s='ab'",
            Refused = "s='a@b'",
        },
        new(
            "like with bracket",
            ["s LIKE '1_2%'", "s LIKE '1_2%'", "s LIKE '1_2%'", "s LIKE '1_2%'"],
            [
                "([s] like '1_2%')",
                "s::text ~~ '1_2%'::text",
                "(`s` like _utf8mb4'1_2%')",
                "`s` like '1_2%'",
                "s LIKE '1_2%'",
            ]
        )
        {
            Accepted = "s='1x23'",
            Refused = "s='12'",
        },
        new(
            "date and time",
            ["dt > '2020-01-01'", "dt > '2020-01-01'", "dt > '2020-01-01'", "dt > '2020-01-01'"],
            [
                "([dt]>'2020-01-01')",
                "dt > '2020-01-01 00:00:00'::timestamp without time zone",
                "(`dt` > _utf8mb4'2020-01-01')",
                "`dt` > '2020-01-01'",
                "dt > '2020-01-01'",
            ]
        )
        {
            Accepted = "dt='2020-01-01 00:00:01'",
            Refused = "dt='2020-01-01 00:00:00'",
        },
        new(
            "date",
            ["dd >= '2020-01-01'", "dd >= '2020-01-01'", "dd >= '2020-01-01'", "dd >= '2020-01-01'"],
            [
                "([dd]>='2020-01-01')",
                "dd >= '2020-01-01'::date",
                "(`dd` >= _utf8mb4'2020-01-01')",
                "`dd` >= '2020-01-01'",
                "dd >= '2020-01-01'",
            ]
        )
        {
            Accepted = "dd='2020-01-01'",
            Refused = "dd='2019-12-31'",
        },
        new(
            "sum and product",
            ["i + j * 2 > 3", "i + j * 2 > 3", "i + j * 2 > 3", "i + j * 2 > 3"],
            ["(([i]+[j]*(2))>(3))", "(i + j * 2) > 3", "((`i` + (`j` * 2)) > 3)", "`i` + `j` * 2 > 3", "i + j * 2 > 3"]
        )
        {
            Accepted = "i=2,j=1",
            Refused = "i=1,j=1",
        },
        new(
            "difference",
            ["i - (j - 1) > 3", "i - (j - 1) > 3", "i - (j - 1) > 3", "i - (j - 1) > 3"],
            [
                "(([i]-([j]-(1)))>(3))",
                "(i - (j - 1)) > 3",
                "((`i` - (`j` - 1)) > 3)",
                "`i` - (`j` - 1) > 3",
                "i - (j - 1) > 3",
            ]
        )
        {
            Accepted = "i=3,j=0",
            Refused = "i=3,j=1",
        },
        new(
            "remainder",
            ["i % 2 = 0", "i % 2 = 0", "i % 2 = 0", "i % 2 = 0"],
            ["([i]%(2)=(0))", "(i % 2) = 0", "((`i` % 2) = 0)", "`i` MOD 2 = 0", "i % 2 = 0"]
        )
        {
            Accepted = "i=4",
            Refused = "i=3",
        },
        new(
            "decimal product",
            ["d * i > 1", "d * i > 1", "d * i > 1", "d * i > 1"],
            ["([d]*[i]>(1))", "(d * i::numeric) > 1::numeric", "((`d` * `i`) > 1)", "`d` * `i` > 1", "d * i > 1"]
        )
        {
            Accepted = "d=0.6,i=2",
            Refused = "d=0.5,i=2",
        },
        new(
            "whole division",
            ["i / 2 > 1", "i / 2 > 1", "i DIV 2 > 1", "i / 2 > 1"],
            ["([i]/(2)>(1))", "(i / 2) > 1", "((`i` DIV 2) > 1)", "`i` DIV 2 > 1", "i / 2 > 1"]
        )
        {
            Accepted = "i=4",
            Refused = "i=3",
        },
        new(
            "decimal division",
            ["d / 2 > 1", "d / 2 > 1", "d / 2 > 1", "d / 2.0 > 1"],
            ["([d]/(2)>(1))", "(d / 2::numeric) > 1::numeric", "((`d` / 2) > 1)", "`d` / 2 > 1", "d / 2.0 > 1"]
        )
        {
            Accepted = "d=2.5",
            Refused = "d=2",
        },
        new(
            "division by decimal",
            ["i / 2.0 > 1", "i / 2.0 > 1", "i / 2.0 > 1", "i / 2.0 > 1"],
            ["([i]/(2.0)>(1))", "(i::numeric / 2.0) > 1::numeric", "((`i` / 2.0) > 1)", "`i` / 2.0 > 1", "i / 2.0 > 1"]
        )
        {
            Accepted = "i=3",
            Refused = "i=2",
        },
        new(
            "negated column",
            ["-i < 5", "-i < 5", "-i < 5", "-i < 5"],
            ["(( -[i])<(5))", "(- i) < 5", "(-(`i`) < 5)", "-`i` < 5", "-i < 5"]
        )
        {
            Accepted = "i=-4",
            Refused = "i=-5",
        },
        new(
            "case",
            [
                "CASE WHEN i > 0 THEN 1 ELSE 0 END = 1",
                "CASE WHEN i > 0 THEN 1 ELSE 0 END = 1",
                "CASE WHEN i > 0 THEN 1 ELSE 0 END = 1",
                "CASE WHEN i > 0 THEN 1 ELSE 0 END = 1",
            ],
            [
                "(case when [i]>(0) then (1) else (0) end=(1))",
                "\nCASE\n    WHEN i > 0 THEN 1\n    ELSE 0\nEND = 1",
                "((case when (`i` > 0) then 1 else 0 end) = 1)",
                "case when `i` > 0 then 1 else 0 end = 1",
                "CASE WHEN i > 0 THEN 1 ELSE 0 END = 1",
            ]
        )
        {
            Accepted = "i=1",
            Refused = "i=0",
        },
        new(
            "case with value",
            [
                "CASE s WHEN 'a' THEN i ELSE j END > 5",
                "CASE s WHEN 'a' THEN i ELSE j END > 5",
                "CASE s WHEN 'a' THEN i ELSE j END > 5",
                "CASE s WHEN 'a' THEN i ELSE j END > 5",
            ],
            [
                "(case [s] when 'a' then [i] else [j] end>(5))",
                "\nCASE s\n    WHEN 'a'::text THEN i\n    ELSE j\nEND > 5",
                "((case `s` when _utf8mb4'a' then `i` else `j` end) > 5)",
                "case `s` when 'a' then `i` else `j` end > 5",
                "CASE s WHEN 'a' THEN i ELSE j END > 5",
            ]
        )
        {
            Accepted = "s='a',i=6,j=1",
            Refused = "s='b',i=6,j=1",
        },
        new(
            "coalesce",
            ["COALESCE(i, 0) > 0", "COALESCE(i, 0) > 0", "COALESCE(i, 0) > 0", "COALESCE(i, 0) > 0"],
            [
                "(coalesce([i],(0))>(0))",
                "COALESCE(i, 0) > 0",
                "(coalesce(`i`,0) > 0)",
                "coalesce(`i`,0) > 0",
                "COALESCE(i, 0) > 0",
            ]
        )
        {
            Accepted = "i=1",
            Refused = "s='a'",
        },
        new(
            "upper",
            ["UPPER(s) = 'A'", "UPPER(s) = 'A'", "UPPER(s) = 'A'", "UPPER(s) = 'A'"],
            [
                "(upper([s])='A')",
                "upper(s::text) = 'A'::text",
                "(upper(`s`) = _utf8mb4'A')",
                "ucase(`s`) = 'A'",
                "UPPER(s) = 'A'",
            ]
        )
        {
            Accepted = "s='a'",
            Refused = "s='b'",
        },
        new(
            "lower",
            ["LOWER(s2) = 'a'", "LOWER(s2) = 'a'", "LOWER(s2) = 'a'", "LOWER(s2) = 'a'"],
            [
                "(lower([s2])='a')",
                "lower(s2) = 'a'::text",
                "(lower(`s2`) = _utf8mb4'a')",
                "lcase(`s2`) = 'a'",
                "LOWER(s2) = 'a'",
            ]
        )
        {
            Accepted = "s2='A'",
            Refused = "s2='B'",
        },
        new(
            "absolute value",
            ["ABS(i) < 5", "ABS(i) < 5", "ABS(i) < 5", "ABS(i) < 5"],
            ["(abs([i])<(5))", "abs(i) < 5", "(abs(`i`) < 5)", "abs(`i`) < 5", "ABS(i) < 5"]
        )
        {
            Accepted = "i=-4",
            Refused = "i=-5",
        },
        new(
            "round",
            ["ROUND(d, 1) > 1", "ROUND(d, 1) > 1", "ROUND(d, 1) > 1", "ROUND(d, 1) > 1"],
            [
                "(round([d],(1))>(1))",
                "round(d, 1) > 1::numeric",
                "(round(`d`,1) > 1)",
                "round(`d`,1) > 1",
                "ROUND(d, 1) > 1",
            ]
        )
        {
            Accepted = "d=1.06",
            Refused = "d=1.04",
        },
        new(
            "floor",
            ["FLOOR(d) > 1", "FLOOR(d) > 1", "FLOOR(d) > 1", "FLOOR(d) > 1"],
            ["(floor([d])>(1))", "floor(d) > 1::numeric", "(floor(`d`) > 1)", "floor(`d`) > 1", "FLOOR(d) > 1"]
        )
        {
            Accepted = "d=2.9",
            Refused = "d=1.9",
        },
        new(
            "ceiling",
            ["CEILING(d) > 1", "CEIL(d) > 1", "CEIL(d) > 1", "CEIL(d) > 1"],
            ["(ceiling([d])>(1))", "ceil(d) > 1::numeric", "(ceiling(`d`) > 1)", "ceiling(`d`) > 1", "CEIL(d) > 1"]
        )
        {
            Accepted = "d=1.1",
            Refused = "d=1",
        },
        new(
            "null if",
            ["NULLIF(i, 0) > 1", "NULLIF(i, 0) > 1", "NULLIF(i, 0) > 1", "NULLIF(i, 0) > 1"],
            [
                "(nullif([i],(0))>(1))",
                "NULLIF(i, 0) > 1",
                "(nullif(`i`,0) > 1)",
                "nullif(`i`,0) > 1",
                "NULLIF(i, 0) > 1",
            ]
        )
        {
            Accepted = "i=0",
            Refused = "i=1",
        },
        new(
            "replace",
            [
                "REPLACE(s, 'a', 'b') <> 'b'",
                "REPLACE(s, 'a', 'b') <> 'b'",
                "REPLACE(s, 'a', 'b') <> 'b'",
                "REPLACE(s, 'a', 'b') <> 'b'",
            ],
            [
                "(replace([s],'a','b')<>'b')",
                "replace(s::text, 'a'::text, 'b'::text) <> 'b'::text",
                "(replace(`s`,_utf8mb4'a',_utf8mb4'b') <> _utf8mb4'b')",
                "replace(`s`,'a','b') <> 'b'",
                "REPLACE(s, 'a', 'b') <> 'b'",
            ]
        )
        {
            Accepted = "s='c'",
            Refused = "s='a'",
        },
        new(
            "trim",
            ["TRIM(s) = 'a'", "TRIM(s) = 'a'", "TRIM(s) = 'a'", "TRIM(s) = 'a'"],
            [
                "(Trim([s])='a')",
                "TRIM(BOTH FROM s) = 'a'::text",
                "(trim(`s`) = _utf8mb4'a')",
                "trim(`s`) = 'a'",
                "TRIM(s) = 'a'",
            ]
        )
        {
            Accepted = "s=' a '",
            Refused = "s='b'",
        },
        new(
            "trim both sides",
            ["LTRIM(RTRIM(s)) = 'a'", "LTRIM(RTRIM(s)) = 'a'", "LTRIM(RTRIM(s)) = 'a'", "LTRIM(RTRIM(s)) = 'a'"],
            [
                "(ltrim(rtrim([s]))='a')",
                "ltrim(rtrim(s::text)) = 'a'::text",
                "(ltrim(rtrim(`s`)) = _utf8mb4'a')",
                "ltrim(rtrim(`s`)) = 'a'",
                "LTRIM(RTRIM(s)) = 'a'",
            ]
        )
        {
            Accepted = "s=' a '",
            Refused = "s='b'",
        },
        new(
            "length",
            ["LEN(s) > 2", "LENGTH(s) > 2", "CHAR_LENGTH(s) > 2", "LENGTH(s) > 2"],
            ["(len([s])>(2))", "length(s::text) > 2", "(char_length(`s`) > 2)", "char_length(`s`) > 2", "LENGTH(s) > 2"]
        )
        {
            Accepted = "s='abc'",
            Refused = "s='ab'",
        },
        new(
            "not empty",
            ["LEN(s) > 0", "char_length(s) > 0", "LENGTH(s) > 0", "LENGTH(s) > 0"],
            [
                "(len([s])>(0))",
                "char_length(s::text) > 0",
                "(length(`s`) > 0)",
                "octet_length(`s`) > 0",
                "LENGTH(s) > 0",
            ]
        )
        {
            Accepted = "s='a'",
            Refused = "s=''",
        },
        new("true", ["b = 1", "b", "b = 1", "b"], ["([b]=(1))", "b", "(`b` = 1)", "`b` = 1", "b"])
        {
            Accepted = "b=TRUE",
            Refused = "b=FALSE",
        },
        new("false", ["b = 0", "NOT b", "NOT b", "NOT b"], ["([b]=(0))", "NOT b", "(0 = `b`)", "`b` = 0", "NOT b"])
        {
            Accepted = "b=FALSE",
            Refused = "b=TRUE",
        },
        new(
            "equals true",
            ["b = 'true'", "b = true", "b = TRUE", "b = TRUE"],
            ["([b]='true')", "b = true", "(`b` = true)", "`b` = 1", "b = TRUE"]
        )
        {
            Accepted = "b=TRUE",
            Refused = "b=FALSE",
        },
        new(
            "flag or value",
            ["b = 0 OR s IS NOT NULL", "NOT b OR s IS NOT NULL", "b = 0 OR s IS NOT NULL", "b = 0 OR s IS NOT NULL"],
            [
                "([b]=(0) OR [s] IS NOT NULL)",
                "NOT b OR s IS NOT NULL",
                "((`b` = 0) or (`s` is not null))",
                "`b` = 0 or `s` is not null",
                "b = 0 OR s IS NOT NULL",
            ]
        )
        {
            Accepted = "b=TRUE,s='a'",
            Refused = "b=TRUE",
        },
        new(
            "substring",
            [
                "SUBSTRING(s, 1, 3) = 'abc'",
                "SUBSTRING(s FROM 1 FOR 3) = 'abc'",
                "SUBSTRING(s, 1, 3) = 'abc'",
                "substr(s, 1, 3) = 'abc'",
            ],
            [
                "(substring([s],(1),(3))='abc')",
                "SUBSTRING(s FROM 1 FOR 3) = 'abc'::text",
                "(substr(`s`,1,3) = _utf8mb4'abc')",
                "substr(`s`,1,3) = 'abc'",
                "substr(s, 1, 3) = 'abc'",
            ]
        )
        {
            Accepted = "s='abcd'",
            Refused = "s='abd'",
        },
        new(
            "left",
            ["LEFT(s, 3) = 'abc'", "LEFT(s, 3) = 'abc'", "LEFT(s, 3) = 'abc'", "substr(s, 1, 3) = 'abc'"],
            [
                "(left([s],(3))='abc')",
                "\"left\"(s::text, 3) = 'abc'::text",
                "(left(`s`,3) = _utf8mb4'abc')",
                "left(`s`,3) = 'abc'",
                "substr(s, 1, 3) = 'abc'",
            ]
        )
        {
            Accepted = "s='abcd'",
            Refused = "s='abd'",
        },
        new(
            "year",
            [
                "YEAR(dt) > 2000",
                "EXTRACT(YEAR FROM dt) > 2000",
                "YEAR(dt) > 2000",
                "CAST(strftime('%Y', dt) AS INTEGER) > 2000",
            ],
            [
                "(datepart(year,[dt])>(2000))",
                "EXTRACT(year FROM dt) > 2000::numeric",
                "(year(`dt`) > 2000)",
                "year(`dt`) > 2000",
                "CAST(strftime('%Y', dt) AS INTEGER) > 2000",
            ]
        )
        {
            Accepted = "dt='2001-01-01 00:00:00'",
            Refused = "dt='2000-12-31 00:00:00'",
        },
        new(
            "month of date",
            ["MONTH(dd) < 7", "EXTRACT(MONTH FROM dd) < 7", "MONTH(dd) < 7", "CAST(strftime('%m', dd) AS INTEGER) < 7"],
            [
                "(datepart(month,[dd])<(7))",
                "EXTRACT(month FROM dd) < 7::numeric",
                "(month(`dd`) < 7)",
                "month(`dd`) < 7",
                "CAST(strftime('%m', dd) AS INTEGER) < 7",
            ]
        )
        {
            Accepted = "dd='2001-06-30'",
            Refused = "dd='2001-07-01'",
        },
        new(
            "joined text",
            ["s + 'x' <> 'ax'", "s || 'x' <> 'ax'", "CONCAT(s, 'x') <> 'ax'", "s || 'x' <> 'ax'"],
            [
                "(([s]+'x')<>'ax')",
                "(s::text || 'x'::text) <> 'ax'::text",
                "(concat(`s`,_utf8mb4'x') <> _utf8mb4'ax')",
                "concat(`s`,'x') <> 'ax'",
                "s || 'x' <> 'ax'",
            ]
        )
        {
            Accepted = "s='b'",
            Refused = "s='a'",
        },
        new(
            "value for null",
            ["ISNULL(s, '') <> ''", "COALESCE(s, '') <> ''", "IFNULL(s, '') <> ''", "ifnull(s, '') <> ''"],
            [
                "(isnull([s],'')<>'')",
                "COALESCE(s, ''::character varying)::text <> ''::text",
                "(ifnull(`s`,_utf8mb4'') <> _utf8mb4'')",
                "ifnull(`s`,'') <> ''",
                "ifnull(s, '') <> ''",
            ]
        )
        {
            Accepted = "s='a'",
            Refused = "i=1",
        },
        new(
            "cast to decimal",
            [
                "CAST(i AS decimal(10,2)) > 1.5",
                "CAST(i AS decimal(10,2)) > 1.5",
                "CAST(i AS decimal(10,2)) > 1.5",
                "CAST(i AS decimal(10,2)) > 1.5",
            ],
            [
                "(CONVERT([decimal](10,2),[i])>(1.5))",
                "i::numeric(10,2) > 1.5",
                "(cast(`i` as decimal(10,2)) > 1.5)",
                "cast(`i` as decimal(10,2)) > 1.5",
                "CAST(i AS decimal(10,2)) > 1.5",
            ]
        )
        {
            Accepted = "i=2",
            Refused = "i=1",
        },
        new(
            "cast to date",
            ["CAST(dt AS date) = dd", "CAST(dt AS date) = dd", "CAST(dt AS date) = dd", "date(dt) = dd"],
            [
                "(CONVERT([date],[dt])=[dd])",
                "dt::date = dd",
                "(cast(`dt` as date) = `dd`)",
                "cast(`dt` as date) = `dd`",
                "date(dt) = dd",
            ]
        )
        {
            Accepted = "dt='2020-01-01 10:00:00',dd='2020-01-01'",
            Refused = "dt='2020-01-02 10:00:00',dd='2020-01-01'",
        },
        new(
            "list with or",
            [
                "i = 1 OR i = 2 OR j = 3",
                "i = 1 OR i = 2 OR j = 3",
                "i = 1 OR i = 2 OR j = 3",
                "i = 1 OR i = 2 OR j = 3",
            ],
            [
                "([i]=(1) OR [i]=(2) OR [j]=(3))",
                "i = 1 OR i = 2 OR j = 3",
                "((`i` = 1) or (`i` = 2) or (`j` = 3))",
                "`i` = 1 or `i` = 2 or `j` = 3",
                "i = 1 OR i = 2 OR j = 3",
            ]
        )
        {
            Accepted = "i=2,j=1",
            Refused = "i=3,j=1",
        },
    ];

    /// <summary>Defaults, with the value that they give.</summary>
    public static readonly TranslationCase[] Defaults =
    [
        new("whole number", ["5", "5", "5", "5"], ["((5))", "5", "5", "5", "5"])
        {
            DotnetType = typeof(int),
            Types = ["int", "int", "int", "int"],
            Value = "5",
        },
        new("negative number", ["-5", "-5", "-5", "-5"], ["((-5))", "'-5'::integer", "-5", "-5", "-5"])
        {
            DotnetType = typeof(int),
            Types = ["int", "int", "int", "int"],
            Value = "-5",
        },
        new(
            "large number",
            ["9999999999", "9999999999", "9999999999", "9999999999"],
            ["((9999999999.))", "'9999999999'::bigint", "9999999999", "9999999999", "9999999999"]
        )
        {
            DotnetType = typeof(long),
            Types = ["bigint", "bigint", "bigint", "bigint"],
            Value = "9999999999",
        },
        new("decimal", ["1.50", "1.50", "1.50", "1.50"], ["((1.50))", "1.50", "1.50", "1.50", "1.50"])
        {
            DotnetType = typeof(decimal),
            Types = ["decimal(10,2)", "decimal(10,2)", "decimal(10,2)", "decimal(10,2)"],
            Value = "1.5",
        },
        new(
            "floating point",
            ["1500.5", "1500.5", "1500.5", "1500.5"],
            ["((1500.5))", "1500.5", "1500.5", "1500.5", "1500.5"]
        )
        {
            DotnetType = typeof(double),
            Types = ["float", "double precision", "double", "real"],
            Value = "1500.5",
        },
        new(
            "text",
            ["'it''s'", "'it''s'", "'it''s'", "'it''s'"],
            ["('it''s')", "'it''s'::character varying", "'it''s'", "'it''s'", "'it''s'"]
        )
        {
            DotnetType = typeof(string),
            Types = ["varchar(20)", "varchar(20)", "varchar(20)", "varchar(20)"],
            Value = "it's",
        },
        new("empty text", ["''", "''", "''", "''"], ["('')", "''::character varying", "''", "''", "''"])
        {
            DotnetType = typeof(string),
            Types = ["varchar(20)", "varchar(20)", "varchar(20)", "varchar(20)"],
            Value = "",
        },
        new("no value", ["NULL", "NULL", "NULL", "NULL"], ["(NULL)", "NULL::character varying", null, null, "NULL"])
        {
            DotnetType = typeof(string),
            Types = ["varchar(20)", "varchar(20)", "varchar(20)", "varchar(20)"],
            Value = "null",
        },
        new(
            "text without limit",
            ["'a b'", "'a b'", "'a b'", "'a b'"],
            ["('a b')", "'a b'::text", "'a b'", "'a b'", "'a b'"]
        )
        {
            DotnetType = typeof(string),
            Types = ["nvarchar(max)", "text", "varchar(20)", "text"],
            Value = "a b",
        },
        new("true", ["1", "true", "1", "1"], ["((1))", "true", "1", "1", "1"])
        {
            DotnetType = typeof(bool),
            Types = ["bit", "boolean", "tinyint(1)", "boolean"],
            Value = "True",
        },
        new("false", ["0", "false", "0", "false"], ["((0))", "false", "0", "0", "false"])
        {
            DotnetType = typeof(bool),
            Types = ["bit", "boolean", "tinyint(1)", "boolean"],
            Value = "False",
        },
        new(
            "current time",
            ["getdate()", "now()", "CURRENT_TIMESTAMP(6)", "(datetime('now','localtime'))"],
            ["(getdate())", "now()", "CURRENT_TIMESTAMP(6)", "current_timestamp(6)", "datetime('now','localtime')"]
        )
        {
            DotnetType = typeof(DateTime),
            Types = ["datetime2", "timestamp", "datetime(6)", "datetime"],
            Value = "now",
        },
        new(
            "current time without fraction",
            ["CURRENT_TIMESTAMP", "CURRENT_TIMESTAMP", "CURRENT_TIMESTAMP", "(datetime('now','localtime'))"],
            [
                "(getdate())",
                "CURRENT_TIMESTAMP",
                "CURRENT_TIMESTAMP",
                "current_timestamp()",
                "datetime('now','localtime')",
            ]
        )
        {
            DotnetType = typeof(DateTime),
            Types = ["datetime", "timestamp(0)", "datetime", "datetime"],
            Value = "now",
        },
        new(
            "current time in utc",
            ["sysutcdatetime()", "(now() at time zone 'utc')", null, "CURRENT_TIMESTAMP"],
            ["(sysutcdatetime())", "(now() AT TIME ZONE 'utc'::text)", null, null, "CURRENT_TIMESTAMP"]
        )
        {
            DotnetType = typeof(DateTime),
            Types = ["datetime2", "timestamp", "datetime(6)", "datetime"],
            Value = "utcnow",
        },
        new(
            "current time with offset",
            ["sysdatetimeoffset()", "now()", "CURRENT_TIMESTAMP(6)", null],
            ["(sysdatetimeoffset())", "now()", "CURRENT_TIMESTAMP(6)", "current_timestamp(6)", null]
        )
        {
            DotnetType = typeof(DateTimeOffset),
            Types = ["datetimeoffset", "timestamptz", "timestamp(6)", null],
            Value = "instant",
        },
        new(
            "current date",
            ["CAST(getdate() AS date)", "CURRENT_DATE", null, "(date('now','localtime'))"],
            ["(CONVERT([date],getdate()))", "CURRENT_DATE", null, null, "date('now','localtime')"]
        )
        {
            DotnetType = typeof(DateOnly),
            Types = ["date", "date", "date", "date"],
            Value = "today",
        },
        new(
            "date",
            ["'2020-02-01'", "'2020-02-01'", "'2020-02-01'", "'2020-02-01'"],
            ["('2020-02-01')", "'2020-02-01'::date", "'2020-02-01'", "'2020-02-01'", "'2020-02-01'"]
        )
        {
            DotnetType = typeof(DateOnly),
            Types = ["date", "date", "date", "date"],
            Value = "2020-02-01",
        },
        new(
            "date and time",
            ["'2020-02-01 10:00:00'", "'2020-02-01 10:00:00'", "'2020-02-01 10:00:00'", "'2020-02-01 10:00:00'"],
            [
                "('2020-02-01 10:00:00')",
                "'2020-02-01 10:00:00'::timestamp without time zone",
                "'2020-02-01 10:00:00.000000'",
                "'2020-02-01 10:00:00.000000'",
                "'2020-02-01 10:00:00'",
            ]
        )
        {
            DotnetType = typeof(DateTime),
            Types = ["datetime2", "timestamp", "datetime(6)", "datetime"],
            Value = "2020-02-01 10:00:00",
        },
        new(
            "new guid",
            ["newid()", "gen_random_uuid()", null, null],
            ["(newid())", "gen_random_uuid()", null, null, null]
        )
        {
            DotnetType = typeof(Guid),
            Types = ["uniqueidentifier", "uuid", null, null],
            Value = "guid",
        },
        new("json", [null, "'{}'", null, null], [null, "'{}'::jsonb", null, null, null])
        {
            DotnetType = typeof(System.Text.Json.JsonDocument),
            Types = [null, "jsonb", null, null],
            Value = "{}",
        },
        new("calculation", ["(1 + 2)", "(1 + 2)", null, "(1 + 2)"], ["((1)+(2))", "(1 + 2)", null, null, "1 + 2"])
        {
            DotnetType = typeof(int),
            Types = ["int", "int", "int", "int"],
            Value = "3",
        },
    ];

    /// <summary>Generated columns, with the value that they give.</summary>
    public static readonly TranslationCase[] GeneratedColumns =
    [
        new(
            "product",
            ["i * d", "i * d", "i * d", "i * d"],
            ["[i]*[d]", "(i)::numeric * d", "`i` * `d`", "`i` * `d`", "i * d"]
        )
        {
            DotnetType = typeof(decimal),
            Types = ["decimal(12,2)", "decimal(12,2)", "decimal(12,2)", "decimal(12,2)"],
            Value = "3.75",
        },
        new(
            "rounded",
            ["i * d", "i * d", "i * d", "i * d"],
            ["[i]*[d]", "(i)::numeric * d", "`i` * `d`", "`i` * `d`", "i * d"]
        )
        {
            DotnetType = typeof(decimal),
            Types = ["decimal(12,1)", "decimal(12,1)", "decimal(12,1)", "decimal(12,1)"],
            Value = "3.8",
        },
        new("sum", ["i + j", "i + j", "i + j", "i + j"], ["[i]+[j]", "i + j", "`i` + `j`", "`i` + `j`", "i + j"])
        {
            DotnetType = typeof(int),
            Types = ["int", "int", "int", "int"],
            Value = "5",
        },
        new(
            "joined",
            ["s + ' ' + s2", "s || ' ' || s2", "concat(s, ' ', s2)", "s || ' ' || s2"],
            [
                "([s]+' ')+[s2]",
                "((s)::text || ' '::text) || s2",
                "concat(`s`,_utf8mb4' ',`s2`)",
                "concat(`s`,' ',`s2`)",
                "s || ' ' || s2",
            ]
        )
        {
            DotnetType = typeof(string),
            Types = ["varchar(120)", "varchar(120)", "varchar(120)", "varchar(120)"],
            Value = "Ab c",
        },
        new(
            "number as text",
            ["CAST(i AS varchar(20))", "i::text", "cast(i as char)", "CAST(i AS text)"],
            [
                "CONVERT([varchar](20),[i])",
                "(i)::text",
                "cast(`i` as char charset utf8mb4)",
                "cast(`i` as char charset latin1)",
                "CAST(i AS text)",
            ]
        )
        {
            DotnetType = typeof(string),
            Types = ["varchar(60)", "varchar(60)", "varchar(60)", "varchar(60)"],
            Value = "3",
        },
        new(
            "choice",
            [
                "CASE WHEN i > 5 THEN 1 ELSE j END",
                "CASE WHEN i > 5 THEN 1 ELSE j END",
                "CASE WHEN i > 5 THEN 1 ELSE j END",
                "CASE WHEN i > 5 THEN 1 ELSE j END",
            ],
            [
                "case when [i]>(5) then (1) else [j] end",
                "CASE\n    WHEN (i > 5) THEN 1\n    ELSE j\nEND",
                "case when (`i` > 5) then 1 else `j` end",
                "case when `i` > 5 then 1 else `j` end",
                "CASE WHEN i > 5 THEN 1 ELSE j END",
            ]
        )
        {
            DotnetType = typeof(int),
            Types = ["int", "int", "int", "int"],
            Value = "2",
        },
        new(
            "name",
            [
                "CASE i WHEN 3 THEN 'three' ELSE 'other' END",
                "CASE i WHEN 3 THEN 'three' ELSE 'other' END",
                "CASE i WHEN 3 THEN 'three' ELSE 'other' END",
                "CASE i WHEN 3 THEN 'three' ELSE 'other' END",
            ],
            [
                "case [i] when (3) then 'three' else 'other' end",
                "CASE i\n    WHEN 3 THEN 'three'::text\n    ELSE 'other'::text\nEND",
                "case `i` when 3 then _utf8mb4'three' else _utf8mb4'other' end",
                "case `i` when 3 then 'three' else 'other' end",
                "CASE i WHEN 3 THEN 'three' ELSE 'other' END",
            ]
        )
        {
            DotnetType = typeof(string),
            Types = ["varchar(60)", "varchar(60)", "varchar(60)", "varchar(60)"],
            Value = "three",
        },
        new(
            "lower",
            ["lower(s)", "lower(s)", "lower(s)", "lower(s)"],
            ["lower([s])", "lower((s)::text)", "lower(`s`)", "lcase(`s`)", "lower(s)"]
        )
        {
            DotnetType = typeof(string),
            Types = ["varchar(60)", "varchar(60)", "varchar(60)", "varchar(60)"],
            Value = "ab",
        },
        new(
            "division",
            ["i / 2.0", "i / 2.0", "i / 2.0", "i / 2.0"],
            ["[i]/(2.0)", "(i)::numeric / 2.0", "`i` / 2.0", "`i` / 2.0", "i / 2.0"]
        )
        {
            DotnetType = typeof(decimal),
            Types = ["decimal(12,2)", "decimal(12,2)", "decimal(12,2)", "decimal(12,2)"],
            Value = "1.5",
        },
        new(
            "division by column",
            ["i / d", "i / d", "i / d", "i * 1.0 / d"],
            ["[i]/[d]", "(i)::numeric / d", "`i` / `d`", "`i` / `d`", "i * 1.0 / d"]
        )
        {
            DotnetType = typeof(decimal),
            Types = ["decimal(12,2)", "decimal(12,2)", "decimal(12,2)", "decimal(12,2)"],
            Value = "2.4",
        },
        new(
            "condition",
            ["CAST(CASE WHEN i > 2 THEN 1 ELSE 0 END AS bit)", "i > 2", "i > 2", "i > 2"],
            ["CONVERT([bit],case when [i]>(2) then (1) else (0) end)", "i > 2", "`i` > 2", "`i` > 2", "i > 2"]
        )
        {
            DotnetType = typeof(bool),
            Types = ["bit", "boolean", "tinyint(1)", "boolean"],
            Value = "True",
        },
        new(
            "day",
            ["CAST(dt AS date)", "dt::date", "cast(dt as date)", "date(dt)"],
            ["CONVERT([date],[dt])", "(dt)::date", "cast(`dt` as date)", "cast(`dt` as date)", "date(dt)"]
        )
        {
            DotnetType = typeof(DateOnly),
            Types = ["date", "date", "date", "date"],
            Value = "2020-02-01",
        },
    ];
}

/// <summary>
/// One piece of SQL in the words of each database.
/// </summary>
/// <param name="Name">What it is.</param>
/// <param name="Sql">The SQL to create it on SQL Server, PostgreSQL, MySQL and SQLite. Null where it does not exist.</param>
/// <param name="Stored">What SQL Server, PostgreSQL, MySQL, MariaDB and SQLite give back.</param>
public sealed record TranslationCase(string Name, string?[] Sql, string?[] Stored)
{
    /// <summary>Gets the types of the column on SQL Server, PostgreSQL, MySQL and SQLite.</summary>
    public string?[] Types { get; init; } = [];

    /// <summary>Gets the .NET type of the column.</summary>
    public Type DotnetType { get; init; } = typeof(string);

    /// <summary>Gets the value that the column gets.</summary>
    public string Value { get; init; } = string.Empty;

    /// <summary>Gets the values of a row that a check accepts.</summary>
    public string Accepted { get; init; } = string.Empty;

    /// <summary>Gets the values of a row that a check refuses.</summary>
    public string Refused { get; init; } = string.Empty;
}

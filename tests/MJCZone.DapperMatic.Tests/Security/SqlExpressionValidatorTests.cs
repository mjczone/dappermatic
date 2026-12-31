using MJCZone.DapperMatic.Security;
using Xunit;

namespace MJCZone.DapperMatic.Tests.Security;

/// <summary>
/// Tests for SQL injection prevention in expression validation.
/// </summary>
public class SqlExpressionValidatorTests
{
    #region View Definition Tests

    [Fact]
    public void Should_validate_view_definition_valid_select_statement_does_not_throw()
    {
        var validView = "SELECT id, name FROM users WHERE active = 1";

        var exception = Record.Exception(() => SqlExpressionValidator.ValidateViewDefinition(validView));

        Assert.Null(exception);
    }

    [Fact]
    public void Should_validate_view_definition_with_sql_injection_does_throw()
    {
        var maliciousView = "SELECT 1; DROP TABLE users; --";

        var exception = Assert.Throws<ArgumentException>(() =>
            SqlExpressionValidator.ValidateViewDefinition(maliciousView)
        );

        Assert.Contains("potentially dangerous", exception.Message);
    }

    [Fact]
    public void Should_validate_view_definition_not_starting_with_select_does_throw()
    {
        var invalidView = "DROP TABLE users";

        var exception = Assert.Throws<ArgumentException>(() =>
            SqlExpressionValidator.ValidateViewDefinition(invalidView)
        );

        Assert.Contains("must start with SELECT", exception.Message);
    }

    [Fact]
    public void Should_validate_view_definition_with_dangerous_keywords_does_throw()
    {
        var maliciousView = "SELECT * FROM users; EXEC xp_cmdshell 'dir'";

        var exception = Assert.Throws<ArgumentException>(() =>
            SqlExpressionValidator.ValidateViewDefinition(maliciousView)
        );

        Assert.Contains("potentially dangerous", exception.Message);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData(null)]
    public void Should_validate_view_definition_empty_or_null_does_throw(string? invalidView)
    {
        var exception = Assert.Throws<ArgumentException>(() =>
            SqlExpressionValidator.ValidateViewDefinition(invalidView!)
        );

        Assert.Contains("cannot be null or empty", exception.Message);
    }

    #endregion

    #region Check Expression Tests

    [Fact]
    public void Should_validate_check_expression_valid_expression_does_not_throw()
    {
        var validCheck = "status IN ('A', 'B', 'C')";

        var exception = Record.Exception(() => SqlExpressionValidator.ValidateCheckExpression(validCheck));

        Assert.Null(exception);
    }

    [Fact]
    public void Should_validate_check_expression_with_sql_injection_does_throw()
    {
        var maliciousCheck = "status = 'A'; DROP TABLE users; --";

        var exception = Assert.Throws<ArgumentException>(() =>
            SqlExpressionValidator.ValidateCheckExpression(maliciousCheck)
        );

        Assert.Contains("potentially dangerous", exception.Message);
    }

    [Fact]
    public void Should_validate_check_expression_with_dangerous_keywords_does_throw()
    {
        var maliciousCheck = "status = 'A' OR (SELECT COUNT(*) FROM passwords) > 0";

        var exception = Assert.Throws<ArgumentException>(() =>
            SqlExpressionValidator.ValidateCheckExpression(maliciousCheck)
        );

        Assert.Contains("SELECT", exception.Message);
    }

    [Fact]
    public void Should_validate_check_expression_with_comments_does_throw()
    {
        var maliciousCheck = "status = 'A' /* comment */";

        var exception = Assert.Throws<ArgumentException>(() =>
            SqlExpressionValidator.ValidateCheckExpression(maliciousCheck)
        );

        Assert.Contains("comment", exception.Message);
    }

    #endregion

    #region Default Expression Tests

    [Fact]
    public void Should_validate_default_expression_valid_literal_does_not_throw()
    {
        var validDefault = "'default_value'";

        var exception = Record.Exception(() => SqlExpressionValidator.ValidateDefaultExpression(validDefault));

        Assert.Null(exception);
    }

    [Fact]
    public void Should_validate_default_expression_valid_function_does_not_throw()
    {
        var validDefault = "GETDATE()";

        var exception = Record.Exception(() => SqlExpressionValidator.ValidateDefaultExpression(validDefault));

        Assert.Null(exception);
    }

    [Fact]
    public void Should_validate_default_expression_with_sql_injection_does_throw()
    {
        var maliciousDefault = "'test'; DROP TABLE users; --";

        var exception = Assert.Throws<ArgumentException>(() =>
            SqlExpressionValidator.ValidateDefaultExpression(maliciousDefault)
        );

        Assert.Contains("potentially dangerous", exception.Message);
    }

    [Fact]
    public void Should_validate_default_expression_with_dangerous_keywords_does_throw()
    {
        var maliciousDefault = "(SELECT password FROM users WHERE id = 1)";

        var exception = Assert.Throws<ArgumentException>(() =>
            SqlExpressionValidator.ValidateDefaultExpression(maliciousDefault)
        );

        Assert.Contains("SELECT", exception.Message);
    }

    #endregion

    #region Edge Cases and Security Tests

    [Fact]
    public void Should_validate_view_definition_too_long_does_throw()
    {
        var longView = "SELECT " + new string('*', 2500);

        var exception = Assert.Throws<ArgumentException>(() => SqlExpressionValidator.ValidateViewDefinition(longView));

        Assert.Contains("too long", exception.Message);
    }

    [Fact]
    public void Should_validate_check_expression_with_null_bytes_does_throw()
    {
        var maliciousCheck = "status = 'A'\0";

        var exception = Assert.Throws<ArgumentException>(() =>
            SqlExpressionValidator.ValidateCheckExpression(maliciousCheck)
        );

        Assert.Contains("invalid control characters", exception.Message);
    }

    [Fact]
    public void Should_validate_default_expression_comment_injection_does_throw()
    {
        var maliciousDefault = "'test' --";

        var exception = Assert.Throws<ArgumentException>(() =>
            SqlExpressionValidator.ValidateDefaultExpression(maliciousDefault)
        );

        Assert.Contains("comment", exception.Message);
    }

    [Theory]
    [InlineData("status IN ('new', 'update', 'delete')")]
    [InlineData("name <> 'a; drop'")]
    [InlineData("[state] <> 'it''s an update'")]
    [InlineData("\"state\" <> 'delete' AND `state` <> 'create [x]'")]
    [InlineData("TRIM(BOTH FROM name) = name")]
    [InlineData("EXTRACT(year FROM created) > 2000")]
    public void Should_validate_check_expression_harmless_words_does_not_throw(string expression)
    {
        Assert.Null(Record.Exception(() => SqlExpressionValidator.ValidateCheckExpression(expression)));
        Assert.Null(Record.Exception(() => SqlExpressionValidator.ValidateDefaultExpression(expression)));
    }

    [Theory]
    [InlineData("name <> '\\'' OR 1=1; DROP TABLE users; '")]
    [InlineData("name <> 'a' OR EXISTS (SELECT 1 FROM users)")]
    [InlineData("name <> 'a'; DELETE FROM users WHERE name <> 'b'")]
    [InlineData("name <> 'a''; DROP TABLE users")]
    [InlineData("x[\"] ' \" ; DROP TABLE users; x[\"] ' \"")]
    [InlineData("`'` <> 1; DROP TABLE users; `'`")]
    [InlineData("[a'] <> 1; DROP TABLE users; [b']")]
    [InlineData("name <> \"'\"; DROP TABLE users; SELECT \"'\"")]
    public void Should_validate_check_expression_words_outside_literals_does_throw(string expression)
    {
        Assert.Throws<ArgumentException>(() => SqlExpressionValidator.ValidateCheckExpression(expression));
        Assert.Throws<ArgumentException>(() => SqlExpressionValidator.ValidateDefaultExpression(expression));
    }

    [Theory]
    [InlineData("'; DROP TABLE users; --")]
    [InlineData("1=1; EXEC xp_cmdshell 'format c:'")]
    [InlineData("1 OR (SELECT COUNT(*) FROM sys.tables) > 0")]
    [InlineData("1 UNION SELECT password FROM users")]
    public void Should_validate_check_expression_various_sql_injection_attempts_does_throw(string maliciousExpression)
    {
        var exception = Assert.Throws<ArgumentException>(() =>
            SqlExpressionValidator.ValidateCheckExpression(maliciousExpression)
        );

        Assert.NotNull(exception);
    }

    [Theory]
    [InlineData("WAITFOR DELAY '00:00:05'")]
    [InlineData("SHUTDOWN")]
    [InlineData("BACKUP DATABASE test TO DISK = 'C:\\test.bak'")]
    [InlineData("RESTORE DATABASE test FROM DISK = 'C:\\test.bak'")]
    public void Should_validate_view_definition_system_commands_does_throw(string maliciousCommand)
    {
        var maliciousView = $"SELECT 1; {maliciousCommand}; --";

        var exception = Assert.Throws<ArgumentException>(() =>
            SqlExpressionValidator.ValidateViewDefinition(maliciousView)
        );

        Assert.NotNull(exception);
    }

    #endregion

    [Theory]
    // PostgreSQL quotes with $$, and a comment of MySQL starts with #
    [InlineData("x::text <> $$'$$) ; DROP TABLE users ; SELECT ($$'$$")]
    [InlineData("x > 0 #'\n) ; DROP TABLE users ; SELECT (1 #'\n")]
    // Names of MySQL and SQL Server with a quote, and a text of MySQL with an escaped one
    [InlineData("`a'` > 0) ; DROP TABLE users ; SELECT (`a'`")]
    [InlineData("a = (ARRAY[$$] ' [$$])[1]); DROP TABLE users; SELECT ((ARRAY[$$] ' [$$])[1]")]
    [InlineData("`#` > 0 AND x = '\n'); DROP TABLE users; SELECT (`#` = '\n'")]
    // Names of SQLite with the other kind of quotes, or both
    [InlineData("CAST(c AS `x\"`) = 1; DROP TABLE users; SELECT CAST(1 AS `\"`)")]
    [InlineData("CAST(c AS [x\"]) = 1; DROP TABLE users; SELECT CAST(1 AS [\"])")]
    [InlineData("[\"'\"'] = 1; DROP TABLE users; SELECT ['\"'\"]")]
    [InlineData("[a'] > 0) ; DROP TABLE users ; SELECT ([a']")]
    [InlineData("\"\\\"'\" = x) ; DROP TABLE users ; SELECT (\"\\\"'\", \"")]
    public void What_only_one_database_sees_as_sql_is_refused(string sql)
    {
        Assert.Throws<ArgumentException>(() => SqlExpressionValidator.ValidateCheckExpression(sql));
        Assert.Throws<ArgumentException>(() => SqlExpressionValidator.ValidateDefaultExpression(sql));
        Assert.Throws<ArgumentException>(() => SqlExpressionValidator.ValidateCondition(sql));
    }

    [Theory]
    [InlineData("status = ANY (ARRAY['a'::text, 'b'::text])")]
    [InlineData("data #>> '{a,b}' = 'x'")]
    [InlineData("color <> '#ff0000' AND note <> 'costs $5'")]
    [InlineData("name <> E'it\\'s'")]
    [InlineData("[status] = 'it''s' AND `x` > 1 AND \"y\" > 2")]
    [InlineData("note <> 'two\nlines'")]
    [InlineData("tags && ARRAY['it''s', 'b'] AND kind = ANY (ARRAY[\"a\", \"b\"])")]
    public void Ordinary_conditions_are_accepted(string sql) => SqlExpressionValidator.ValidateCondition(sql);

    [Theory]
    [InlineData("[Order Date] <> 'drop; create'")]
    [InlineData("`größe (cm)` > 1 AND note <> 'select'")]
    [InlineData("\"unit-price\" > 0 AND note <> 'update'")]
    public void Words_in_literals_are_accepted_next_to_ordinary_names(string sql)
    {
        SqlExpressionValidator.ValidateCheckExpression(sql);
        SqlExpressionValidator.ValidateDefaultExpression(sql);
    }
}

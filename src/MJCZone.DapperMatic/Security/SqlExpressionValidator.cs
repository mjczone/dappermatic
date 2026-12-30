using System.Text.RegularExpressions;

namespace MJCZone.DapperMatic.Security;

/// <summary>
/// Provides SQL expression validation to prevent SQL injection attacks.
/// </summary>
internal static partial class SqlExpressionValidator
{
    /// <summary>
    /// Maximum allowed length for SQL expressions.
    /// </summary>
    private const int MaxExpressionLength = 2000;

    /// <summary>
    /// Dangerous SQL keywords and patterns that are not allowed in expressions.
    /// </summary>
    private static readonly string[] DangerousPatterns =
    [
        "--",
        "/*",
        "*/",
        "xp_",
        "sp_",
        "EXEC",
        "EXECUTE",
        "DECLARE",
        "WHILE",
        "IF",
        "GOTO",
        "WAITFOR",
        "SHUTDOWN",
        "BACKUP",
        "RESTORE",
        "KILL",
        "DBCC",
        "BULK",
        "OPENROWSET",
        "OPENQUERY",
        "OPENDATASOURCE",
        "OPENXML",
        "ALTER",
        "CREATE",
        "DROP",
        "TRUNCATE",
        "MERGE",
    ];

    /// <summary>
    /// Additional dangerous patterns for DDL context (more restrictive).
    /// </summary>
    /// <remarks>
    /// FROM is not one of them: it reads no table without SELECT, and PostgreSQL stores TRIM(name) as TRIM(BOTH FROM name).
    /// </remarks>
    private static readonly string[] DdlDangerousPatterns =
    [
        ";",
        "INSERT",
        "UPDATE",
        "DELETE",
        "SELECT",
        "UNION",
        "JOIN",
        "WHERE",
        "INTO",
    ];

    /// <summary>
    /// Words that do not belong in the condition of a policy, which only reads.
    /// </summary>
    private static readonly string[] PolicyDangerousWords =
    [
        "ALTER",
        "CREATE",
        "DROP",
        "TRUNCATE",
        "INSERT",
        "UPDATE",
        "DELETE",
        "MERGE",
        "GRANT",
        "REVOKE",
        "COPY",
        "EXECUTE",
        "INTO",
    ];

    /// <summary>
    /// Validates a view definition SQL expression.
    /// </summary>
    /// <param name="viewDefinition">The view definition SQL.</param>
    /// <param name="parameterName">The parameter name for error reporting.</param>
    /// <exception cref="ArgumentException">Thrown when the expression is invalid or potentially dangerous.</exception>
    public static void ValidateViewDefinition(string viewDefinition, string parameterName = "viewDefinition")
    {
        ValidateBasicExpression(viewDefinition, parameterName);

        // View definitions must start with SELECT
        var trimmed = viewDefinition.Trim();
        if (!trimmed.StartsWith("SELECT", StringComparison.OrdinalIgnoreCase))
        {
            throw new ArgumentException("View definition must start with SELECT statement", parameterName);
        }

        // View definitions are less restrictive since they're legitimate SELECT statements
        // Only check for the most dangerous patterns
        var viewDangerousPatterns = new[]
        {
            "--",
            "/*",
            "*/",
            "xp_",
            "sp_",
            "EXEC",
            "EXECUTE",
            "DECLARE",
            "WHILE",
            "IF",
            "GOTO",
            "WAITFOR",
            "SHUTDOWN",
            "BACKUP",
            "RESTORE",
            "KILL",
            "DBCC",
            "BULK",
            "OPENROWSET",
            "OPENQUERY",
            "OPENDATASOURCE",
            "OPENXML",
        };
        ValidateAgainstPatterns(viewDefinition, viewDangerousPatterns, parameterName);

        // Check for multiple statements (semicolon followed by non-whitespace)
        // Allow trailing semicolons as they're valid SQL
        if (viewDefinition.Contains(';', StringComparison.Ordinal))
        {
            var statements = viewDefinition.Split(
                ';',
                StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries
            );
            if (statements.Length > 1)
            {
                throw new ArgumentException("View definition cannot contain multiple SQL statements", parameterName);
            }
        }
    }

    /// <summary>
    /// Validates a check constraint expression.
    /// </summary>
    /// <param name="checkExpression">The check constraint expression.</param>
    /// <param name="parameterName">The parameter name for error reporting.</param>
    /// <exception cref="ArgumentException">Thrown when the expression is invalid or potentially dangerous.</exception>
    public static void ValidateCheckExpression(string checkExpression, string parameterName = "checkExpression")
    {
        ValidateBasicExpression(checkExpression, parameterName);
        checkExpression = WithoutLiterals(checkExpression);
        ValidateAgainstPatterns(
            checkExpression,
            DangerousPatterns.Concat(DdlDangerousPatterns).ToArray(),
            parameterName
        );

        // Check constraints should not contain semicolons (multiple statements)
        if (checkExpression.Contains(';', StringComparison.Ordinal))
        {
            throw new ArgumentException(
                "Check constraint expression cannot contain multiple statements",
                parameterName
            );
        }
    }

    /// <summary>
    /// Validates a default constraint expression.
    /// </summary>
    /// <param name="defaultExpression">The default constraint expression.</param>
    /// <param name="parameterName">The parameter name for error reporting.</param>
    /// <exception cref="ArgumentException">Thrown when the expression is invalid or potentially dangerous.</exception>
    public static void ValidateDefaultExpression(string defaultExpression, string parameterName = "defaultExpression")
    {
        ValidateBasicExpression(defaultExpression, parameterName);
        defaultExpression = WithoutLiterals(defaultExpression);
        ValidateAgainstPatterns(
            defaultExpression,
            DangerousPatterns.Concat(DdlDangerousPatterns).ToArray(),
            parameterName
        );

        // Default expressions should not contain semicolons (multiple statements)
        if (defaultExpression.Contains(';', StringComparison.Ordinal))
        {
            throw new ArgumentException(
                "Default constraint expression cannot contain multiple statements",
                parameterName
            );
        }
    }

    /// <summary>
    /// Validates the condition of a PostgreSQL policy. Unlike a check constraint, it can contain subqueries.
    /// </summary>
    /// <param name="condition">The condition.</param>
    /// <param name="parameterName">The parameter name for error reporting.</param>
    /// <exception cref="ArgumentException">Thrown when the condition could contain more than a condition.</exception>
    public static void ValidateCondition(string condition, string parameterName = "condition")
    {
        // With standard_conforming_strings off, \' does not end an ordinary literal, so what follows could be read as SQL
        if (QuotedTextRegex().Matches(condition).Any(m => m.Value[0] == '\'' && m.Value.Contains("\\'", StringComparison.Ordinal)))
        {
            throw new ArgumentException("A literal in a condition cannot have a backslash before a quote", parameterName);
        }

        // Another database could see the end of a literal or a comment somewhere else. An array of PostgreSQL has whole literals.
        var text = QuotedTextRegex().Replace(condition, m => m.Value[0] is 'e' or 'E' ? "''" : m.Value);
        var parts = LiteralOrNameRegex().Matches(text).Select(m => m.Value).ToList();
        if (
            parts.Exists(p =>
                p[0] switch
                {
                    '\'' => false,
                    '[' => QuotedTextRegex().Replace(p, string.Empty).AsSpan().IndexOfAny('\'', '"') >= 0,
                    _ => p.AsSpan(1, p.Length - 2).IndexOfAny("'\"\\") >= 0,
                }
            )
            || (
                parts.Exists(p => p.AsSpan().IndexOfAny("\r\n") >= 0)
                && LiteralOrNameRegex().Replace(text, string.Empty).Contains('#', StringComparison.Ordinal)
            )
        )
        {
            throw new ArgumentException("It is not clear where a literal or a name in the condition ends", parameterName);
        }

        // The text of literals and quoted names cannot end the condition, whatever it says
        var sanitized = QuotedTextRegex().Replace(condition, "''");
        ValidateBasicExpression(sanitized, parameterName);

        if (sanitized.Replace("''", string.Empty, StringComparison.Ordinal).IndexOfAny([';', '$', '\'', '"']) >= 0)
        {
            throw new ArgumentException("A condition cannot contain ';', '$' or an open quote", parameterName);
        }

        var depth = 0;
        foreach (var c in sanitized)
        {
            depth += c switch
            {
                '(' => 1,
                ')' => -1,
                _ => 0,
            };
            if (depth < 0)
            {
                break;
            }
        }

        if (depth != 0)
        {
            throw new ArgumentException("The parentheses of a condition do not match", parameterName);
        }

        ValidateAgainstPatterns(sanitized, PolicyDangerousWords, parameterName);
    }

    /// <summary>
    /// Validates the definition of a constraint, which <c>ALTER TABLE</c> could follow with another change.
    /// </summary>
    /// <param name="definition">The definition, without the name of the constraint.</param>
    /// <param name="parameterName">The parameter name for error reporting.</param>
    /// <exception cref="ArgumentException">Thrown when the definition is invalid or could be more than a definition.</exception>
    public static void ValidateConstraintDefinition(string definition, string parameterName = "definition")
    {
        ValidateCondition(definition, parameterName);

        var depth = 0;
        foreach (var c in QuotedTextRegex().Replace(definition, "''"))
        {
            depth += c switch
            {
                '(' => 1,
                ')' => -1,
                _ => 0,
            };
            if (c == ',' && depth == 0)
            {
                throw new ArgumentException("A definition cannot contain ',' outside parentheses", parameterName);
            }
        }
    }

    /// <summary>
    /// Performs basic validation on any SQL expression.
    /// </summary>
    /// <param name="expression">The expression to validate.</param>
    /// <param name="parameterName">The parameter name for error reporting.</param>
    /// <exception cref="ArgumentException">Thrown when the expression is invalid.</exception>
    private static void ValidateBasicExpression(string expression, string parameterName)
    {
        if (string.IsNullOrWhiteSpace(expression))
        {
            throw new ArgumentException("Expression cannot be null or empty", parameterName);
        }

        if (expression.Length > MaxExpressionLength)
        {
            throw new ArgumentException($"Expression too long (max {MaxExpressionLength} characters)", parameterName);
        }

        // Check for SQL comments before removing them
        if (expression.Contains("--", StringComparison.Ordinal) || expression.Contains("/*", StringComparison.Ordinal))
        {
            throw new ArgumentException(
                "Expression contains potentially dangerous SQL pattern: comment",
                parameterName
            );
        }

        // Remove SQL comments to prevent comment-based injection
        var sanitized = RemoveSqlComments(expression);

        // Check for null bytes and other control characters
        if (sanitized.Any(c => c < 32 && c != '\t' && c != '\n' && c != '\r'))
        {
            throw new ArgumentException("Expression contains invalid control characters", parameterName);
        }
    }

    /// <summary>
    /// Validates an expression against dangerous patterns.
    /// </summary>
    /// <param name="expression">The expression to validate.</param>
    /// <param name="patterns">The dangerous patterns to check for.</param>
    /// <param name="parameterName">The parameter name for error reporting.</param>
    /// <exception cref="ArgumentException">Thrown when dangerous patterns are found.</exception>
    private static void ValidateAgainstPatterns(string expression, string[] patterns, string parameterName)
    {
        var sanitized = RemoveSqlComments(expression);

        foreach (var pattern in patterns)
        {
            if (ContainsDangerousPattern(sanitized, pattern))
            {
                throw new ArgumentException(
                    $"Expression contains potentially dangerous SQL pattern: {pattern}",
                    parameterName
                );
            }
        }
    }

    /// <summary>
    /// Checks if the expression contains a dangerous pattern, accounting for word boundaries.
    /// </summary>
    /// <param name="expression">The expression to check.</param>
    /// <param name="pattern">The pattern to look for.</param>
    /// <returns>True if the dangerous pattern is found.</returns>
    private static bool ContainsDangerousPattern(string expression, string pattern)
    {
        // Check if pattern is purely alphabetic (only contains letters)
        var isAlphabeticOnly = pattern.All(char.IsLetter);

        // For purely alphabetic patterns, use word boundary matching to avoid false positives
        // (e.g., "IF" should not match "Modified")
        if (isAlphabeticOnly)
        {
            var regex = new Regex($@"\b{Regex.Escape(pattern)}\b", RegexOptions.IgnoreCase);
            return regex.IsMatch(expression);
        }

        // For patterns with special characters (e.g., "xp_", "sp_", "--", "/*"),
        // use simple contains check
        return expression.Contains(pattern, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    /// Empties the literals of an expression, because no word in them can do anything.
    /// </summary>
    /// <param name="expression">The expression.</param>
    /// <returns>The expression, unchanged when a database could disagree about where a literal ends.</returns>
    private static string WithoutLiterals(string expression)
    {
        // Each database has its own quotes for names, so what is a name in one of them can start a literal or a comment in
        // another. That is why a name can have only characters that mean nothing anywhere.
        var isClear =
            !expression.Contains('\\', StringComparison.Ordinal)
            && LiteralOrNameRegex()
                .Matches(expression)
                .All(m => m.Value[0] == '\'' || HarmlessNameRegex().IsMatch(m.Value))
            && !LiteralOrNameRegex().Replace(expression, string.Empty).AsSpan().ContainsAny("'\"`[]$#");
        return isClear
            ? LiteralOrNameRegex().Replace(expression, m => m.Value[0] == '\'' ? "''" : m.Value)
            : expression;
    }

    /// <summary>
    /// Removes SQL comments from an expression to prevent comment-based injection.
    /// </summary>
    /// <param name="expression">The expression to clean.</param>
    /// <returns>The expression with comments removed.</returns>
    private static string RemoveSqlComments(string expression)
    {
        // Remove single-line comments
        expression = SingleLineCommentsRegex().Replace(expression, string.Empty);

        // Remove multi-line comments
        expression = MultiLineCommentsRegex().Replace(expression, string.Empty);

        return expression.Trim();
    }

    [GeneratedRegex(@"--.*$", RegexOptions.Multiline)]
    private static partial Regex SingleLineCommentsRegex();

    // A literal with escapes (E'...'), an ordinary literal, or a quoted name
    [GeneratedRegex(@"(?<!\w)[eE]'(?:[^'\\]|\\.|'')*'|'(?:[^']|'')*'|""(?:[^""]|"""")*""", RegexOptions.Singleline)]
    private static partial Regex QuotedTextRegex();

    [GeneratedRegex(@"'(?:[^']|'')*'|""[^""]*""|`[^`]*`|\[[^\]]*\]", RegexOptions.Singleline)]
    private static partial Regex LiteralOrNameRegex();

    [GeneratedRegex(@"^.[\w .,:()/%&@+-]*.\z", RegexOptions.Singleline)]
    private static partial Regex HarmlessNameRegex();

    [GeneratedRegex(@"/\*.*?\*/", RegexOptions.Singleline)]
    private static partial Regex MultiLineCommentsRegex();
}

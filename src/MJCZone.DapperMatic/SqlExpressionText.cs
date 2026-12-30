using System.Text.RegularExpressions;

namespace MJCZone.DapperMatic;

/// <summary>
/// Reads the text of SQL expressions, such as the condition of an index or of a check constraint.
/// </summary>
internal static partial class SqlExpressionText
{
    /// <summary>
    /// Removes the parentheses around a whole expression, but not those of <c>(a) + (b)</c>.
    /// </summary>
    /// <param name="expression">The expression.</param>
    /// <returns>The expression without them.</returns>
    public static string StripParentheses(string expression)
    {
        var text = expression.Trim();
        while (text.Length > 1 && text[0] == '(' && FindClosingParenthesis(text) == text.Length - 1)
        {
            text = text[1..^1].Trim();
        }

        return text;
    }

    /// <summary>
    /// Determines whether an expression uses a column.
    /// </summary>
    /// <param name="expression">The expression.</param>
    /// <param name="columnName">The name of the column.</param>
    /// <returns><c>true</c> if it does; otherwise, <c>false</c>.</returns>
    /// <remarks>Text in quotes is a value, and the name of a function or of the type in a cast is not a column.</remarks>
    public static bool Mentions(string? expression, string columnName) =>
        expression is not null
        && Regex.IsMatch(
            NotColumns().Replace(expression, "''"),
            $@"(?<!\w){Regex.Escape(columnName)}(?!\w|\s*\()",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant
        );

    /// <summary>
    /// Removes the quotes around the names in an expression, whichever database they are of.
    /// </summary>
    /// <param name="expression">The expression.</param>
    /// <returns>The expression without them.</returns>
    public static string WithoutNameQuotes(string expression) => NameQuotes().Replace(expression, string.Empty);

    [GeneratedRegex("""["`\[\]]""")]
    private static partial Regex NameQuotes();

    // A literal, or a type such as ::timestamp(3) without time zone or AS date
    [GeneratedRegex(
        """
            '(?:[^']|'')*'
            |(?:::\s*|\bAS\s+)"?\w+"?(?:\."?\w+"?)?(?:\s*\([\d\s,]*\))?(?:\s+(?:varying|precision|with(?:out)?\s+time\s+zone)\b)*
            """,
        RegexOptions.IgnoreCase | RegexOptions.IgnorePatternWhitespace | RegexOptions.CultureInvariant
    )]
    private static partial Regex NotColumns();

    private static int FindClosingParenthesis(string text)
    {
        var depth = 0;
        for (var i = 0; i < text.Length; i++)
        {
            switch (text[i])
            {
                case '(':
                    depth++;
                    break;
                case ')' when --depth == 0:
                    return i;
                case '\'' or '"' or '`' or '[':
                    // A quote written twice inside quotes starts and ends an empty part, so it needs no special care
                    var close = text.IndexOf(text[i] == '[' ? ']' : text[i], i + 1);
                    if (close < 0)
                    {
                        return -1;
                    }

                    i = close;
                    break;
            }
        }

        return -1;
    }
}

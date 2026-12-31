using System.Text.RegularExpressions;

namespace MJCZone.DapperMatic.Providers.Base;

/// <summary>
/// Finds the parts of a <c>CREATE FUNCTION</c> statement that a database keeps as text.
/// </summary>
internal static partial class SqlFunctionText
{
    /// <summary>
    /// Splits SQL into words, texts and names in quotes, comments and other characters.
    /// </summary>
    /// <param name="sql">The SQL.</param>
    /// <param name="hasBackslashes">Whether a backslash escapes a quote, as in MySQL.</param>
    /// <returns>The tokens, with their places. Comments are left out.</returns>
    public static List<Match> Tokenize(string sql, bool hasBackslashes = false) =>
        [
            .. (hasBackslashes ? BackslashTokenRegex() : TokenRegex())
                .Matches(sql)
                .Where(t =>
                    !t.Value.StartsWith("--", StringComparison.Ordinal)
                    && !t.Value.StartsWith("/*", StringComparison.Ordinal)
                    && !(hasBackslashes && t.Value[0] == '#')
                ),
        ];

    /// <summary>
    /// Finds the token that closes a parenthesis.
    /// </summary>
    /// <param name="tokens">The tokens.</param>
    /// <param name="open">The index of the token that opens it.</param>
    /// <returns>The index of the token that closes it, or -1.</returns>
    public static int FindClosing(IReadOnlyList<Match> tokens, int open)
    {
        var depth = 0;
        for (var i = open; i < tokens.Count; i++)
        {
            depth += tokens[i].Value switch { "(" => 1, ")" => -1, _ => 0 };
            if (depth == 0)
            {
                return i;
            }
        }

        return -1;
    }

    /// <summary>
    /// Finds the first token outside parentheses that is one of some words.
    /// </summary>
    /// <param name="tokens">The tokens.</param>
    /// <param name="start">The index to start at.</param>
    /// <param name="words">The words, in capitals.</param>
    /// <returns>The index of the token, or -1.</returns>
    public static int FindWord(IReadOnlyList<Match> tokens, int start, params string[] words)
    {
        for (var i = start; i < tokens.Count; i++)
        {
            if (tokens[i].Value == "(")
            {
                i = FindClosing(tokens, i);
                if (i < 0)
                {
                    return -1;
                }
            }
            else if (words.Contains(tokens[i].Value, StringComparer.OrdinalIgnoreCase))
            {
                return i;
            }
        }

        return -1;
    }

    [GeneratedRegex(
        """--[^\n]*|/\*.*?\*/|'(?:[^']|'')*'|\[(?:[^\]]|\]\])*\]|"(?:[^"]|"")*"|@?\w+|\S""",
        RegexOptions.Singleline | RegexOptions.CultureInvariant
    )]
    private static partial Regex TokenRegex();

    [GeneratedRegex(
        """(?:--(?=\s|\z)|\#)[^\n]*|/\*.*?\*/|'(?:[^'\\]|''|\\.)*'|`(?:[^`]|``)*`|"(?:[^"\\]|""|\\.)*"|\w+|\S""",
        RegexOptions.Singleline | RegexOptions.CultureInvariant
    )]
    private static partial Regex BackslashTokenRegex();
}

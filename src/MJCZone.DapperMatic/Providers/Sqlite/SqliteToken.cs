namespace MJCZone.DapperMatic.Providers.Sqlite;

/// <summary>
/// A word, a quoted name, a string, a symbol, or everything between two parentheses, in a SQLite statement.
/// </summary>
/// <param name="start">Where it starts in the statement.</param>
/// <param name="end">Where it ends, exclusive.</param>
/// <param name="text">Its text, with the quotes or parentheses.</param>
internal sealed class SqliteToken(int start, int end, string text)
{
    /// <summary>
    /// Gets where the token starts in the statement.
    /// </summary>
    public int Start { get; } = start;

    /// <summary>
    /// Gets where the token ends, exclusive.
    /// </summary>
    public int End { get; } = end;

    /// <summary>
    /// Gets the text, with the quotes or parentheses.
    /// </summary>
    public string Text { get; } = text;

    /// <summary>
    /// Gets a value indicating whether this is everything between two parentheses.
    /// </summary>
    public bool IsGroup => Text[0] == '(';

    /// <summary>
    /// Gets the text without its quotes.
    /// </summary>
    public string Name =>
        Text[0] switch
        {
            '"' or '\'' or '`' when Text.Length > 1 => Text[1..^1]
                .Replace(new string(Text[0], 2), Text[..1], StringComparison.Ordinal),
            '[' when Text.Length > 1 => Text[1..^1],
            _ => Text,
        };

    /// <summary>
    /// Splits a statement into tokens. Comments and white space are left out.
    /// </summary>
    /// <param name="sql">The statement, or a part of it.</param>
    /// <param name="group">Whether everything between two parentheses is one token.</param>
    /// <returns>The tokens.</returns>
    public static List<SqliteToken> Split(string sql, bool group = true)
    {
        var tokens = new List<SqliteToken>();
        for (var i = 0; i < sql.Length; )
        {
            if (char.IsWhiteSpace(sql[i]))
            {
                i++;
                continue;
            }

            var end = FindEnd(sql, i);
            if (IsComment(sql, i))
            {
                i = end;
                continue;
            }

            if (group && sql[i] == '(')
            {
                for (var depth = 1; depth > 0 && end < sql.Length; )
                {
                    depth += sql[end] switch
                    {
                        '(' => 1,
                        ')' => -1,
                        _ => 0,
                    };
                    end = FindEnd(sql, end);
                }
            }

            tokens.Add(new SqliteToken(i, end, sql[i..end]));
            i = end;
        }

        return tokens;
    }

    /// <summary>
    /// Determines whether the token is a keyword.
    /// </summary>
    /// <param name="keyword">The keyword.</param>
    /// <returns><c>true</c> if it is; otherwise, <c>false</c>.</returns>
    public bool Is(string keyword) => Text.Equals(keyword, StringComparison.OrdinalIgnoreCase);

    private static bool IsComment(string sql, int start) =>
        string.CompareOrdinal(sql, start, "--", 0, 2) == 0 || string.CompareOrdinal(sql, start, "/*", 0, 2) == 0;

    private static int FindEnd(string sql, int start)
    {
        var c = sql[start];
        if (IsComment(sql, start))
        {
            var close = c == '-' ? sql.IndexOf('\n', start) : sql.IndexOf("*/", start + 2, StringComparison.Ordinal);
            return close < 0 ? sql.Length : close + (c == '-' ? 1 : 2);
        }

        // A blob, such as x'00ff'
        if (c is 'x' or 'X' && start + 1 < sql.Length && sql[start + 1] == '\'')
        {
            return FindEnd(sql, start + 1);
        }

        if (c is '"' or '\'' or '`' or '[')
        {
            var quote = c == '[' ? ']' : c;
            for (var i = start + 1; i < sql.Length; i++)
            {
                if (sql[i] != quote)
                {
                    continue;
                }

                if (c != '[' && i + 1 < sql.Length && sql[i + 1] == quote)
                {
                    i++;
                    continue;
                }

                return i + 1;
            }

            return sql.Length;
        }

        var end = start + 1;
        if (IsWord(c))
        {
            while (end < sql.Length && IsWord(sql[end]))
            {
                end++;

                // The exponent of a number, such as 1e-5
                if (
                    end + 1 < sql.Length
                    && sql[end] is '-' or '+'
                    && sql[end - 1] is 'e' or 'E'
                    && char.IsDigit(sql[end + 1])
                    && (char.IsDigit(c) || c == '.')
                    && !sql.AsSpan(start, end - start).StartsWith("0x", StringComparison.OrdinalIgnoreCase)
                )
                {
                    end++;
                }
            }
        }

        return end;
    }

    private static bool IsWord(char c) => char.IsLetterOrDigit(c) || c is '_' or '$' or '.' || c > 127;
}

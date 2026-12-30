using System.Text.RegularExpressions;

namespace MJCZone.DapperMatic.Providers.Base.Expressions;

internal abstract partial class SqlExpressionReader
{
    private List<SqlExpressionToken> _tokens = [];
    private int _position;

    /// <summary>
    /// Gets the characters that can start a name in quotes.
    /// </summary>
    protected virtual string NameQuotes => "\"";

    /// <summary>
    /// Gets a value indicating whether a backslash changes the character after it in a text.
    /// </summary>
    protected virtual bool HasBackslashEscapes => false;

    /// <summary>
    /// Gets the present part of the expression.
    /// </summary>
    protected SqlExpressionToken Current => Peek(0);

    /// <summary>
    /// Gets the length of what this database can write directly before a text, such as N on SQL Server.
    /// </summary>
    /// <param name="sql">The SQL.</param>
    /// <param name="position">Where it can start.</param>
    /// <returns>The length, or 0 if there is none here.</returns>
    protected virtual int GetTextPrefixLength(string sql, int position) => 0;

    /// <summary>
    /// Gets a part of the expression without reading it.
    /// </summary>
    /// <param name="offset">How many parts after the present one.</param>
    /// <returns>The part.</returns>
    protected SqlExpressionToken Peek(int offset) =>
        _position + offset < _tokens.Count ? _tokens[_position + offset] : default;

    /// <summary>
    /// Reads the present part of the expression.
    /// </summary>
    /// <returns>The part.</returns>
    protected SqlExpressionToken Next()
    {
        var token = Current;
        _position++;
        return token;
    }

    /// <summary>
    /// Reads words or symbols, if they are next.
    /// </summary>
    /// <param name="texts">The words or symbols.</param>
    /// <returns><c>true</c> if they were next; otherwise, <c>false</c>, and nothing was read.</returns>
    protected bool Skip(params string[] texts)
    {
        if (texts.Where((text, i) => !Peek(i).Is(text)).Any())
        {
            return false;
        }

        _position += texts.Length;
        return true;
    }

    /// <summary>
    /// Reads a word or symbol that has to be next.
    /// </summary>
    /// <param name="text">The word or symbol.</param>
    protected void Expect(string text)
    {
        if (!Skip(text))
        {
            throw Unexpected();
        }
    }

    /// <summary>
    /// Creates the exception for a part that DapperMatic does not know.
    /// </summary>
    /// <returns>The exception.</returns>
    protected SqlTranslationException Unexpected() =>
        new(
            Current.Type == SqlExpressionTokenType.End
                ? "the expression ends too early"
                : $"DapperMatic does not know '{Current.Text}' here"
        );

    private List<SqlExpressionToken> Split(string sql)
    {
        var tokens = new List<SqlExpressionToken>();
        for (var i = 0; i < sql.Length; )
        {
            var c = sql[i];
            if (char.IsWhiteSpace(c))
            {
                i++;
            }
            else if (sql.AsSpan(i).StartsWith("--") || sql.AsSpan(i).StartsWith("/*"))
            {
                throw new SqlTranslationException("it has a comment");
            }
            else if (c == '\'' || GetTextPrefixLength(sql, i) > 0)
            {
                i += c == '\'' ? 0 : GetTextPrefixLength(sql, i);
                c = '\'';
                tokens.Add(new(SqlExpressionTokenType.Text, ReadQuoted(sql, ref i, c, HasBackslashEscapes)));
            }
            else if (NameQuotes.Contains(c, StringComparison.Ordinal))
            {
                tokens.Add(new(SqlExpressionTokenType.Name, ReadQuoted(sql, ref i, c == '[' ? ']' : c, false)));
            }
            else if (Plain().Match(sql, i) is { Success: true } match)
            {
                var type =
                    match.Groups["word"].Success ? SqlExpressionTokenType.Word
                    : match.Groups["number"].Success ? SqlExpressionTokenType.Number
                    : SqlExpressionTokenType.Symbol;
                tokens.Add(new(type, match.Value));
                i += match.Length;
            }
            else
            {
                throw new SqlTranslationException($"DapperMatic does not know '{c}'");
            }
        }

        return tokens;
    }

    private static string ReadQuoted(string sql, ref int position, char quote, bool hasBackslashEscapes)
    {
        var text = new System.Text.StringBuilder();
        for (var i = position + 1; i < sql.Length; i++)
        {
            var c = sql[i];
            var next = i + 1 < sql.Length ? sql[i + 1] : '\0';
            if (c == '\\' && hasBackslashEscapes)
            {
                // The meaning of the others depends on the settings of the server
                if (next != '\'' && next != '"')
                {
                    throw new SqlTranslationException("a text has a backslash");
                }

                text.Append(next);
                i++;
            }
            else if (c != quote)
            {
                text.Append(c);
            }
            else if (next == quote)
            {
                text.Append(c);
                i++;
            }
            else
            {
                position = i + 1;
                return text.ToString();
            }
        }

        throw new SqlTranslationException("a quote is not closed");
    }

    [GeneratedRegex(
        """
            \G(?:
                (?<number>(?:\d+(?:\.\d*)?|\.\d+)(?:[eE][+-]?\d+)?)(?![\w.])
                |(?<word>[^\W\d]\w*)
                |::|<=>|<>|!=|<=|>=|==|\|\||!?~~\*?|[-+*/%(),.=<>\[\]]
            )
            """,
        RegexOptions.IgnorePatternWhitespace | RegexOptions.CultureInvariant
    )]
    private static partial Regex Plain();
}

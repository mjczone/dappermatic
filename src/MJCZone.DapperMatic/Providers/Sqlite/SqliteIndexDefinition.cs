namespace MJCZone.DapperMatic.Providers.Sqlite;

/// <summary>
/// The keys and the condition in the <c>CREATE INDEX</c> statement that SQLite stores for an index.
/// </summary>
/// <param name="keys">The keys.</param>
/// <param name="condition">The condition, or null.</param>
internal sealed class SqliteIndexDefinition(IReadOnlyList<string> keys, string? condition)
{
    /// <summary>
    /// Gets the text of each key, without its order.
    /// </summary>
    public IReadOnlyList<string> Keys { get; } = keys;

    /// <summary>
    /// Gets the condition that a row must meet to be in the index, or null.
    /// </summary>
    public string? Condition { get; } = condition;

    /// <summary>
    /// Reads a statement.
    /// </summary>
    /// <param name="sql">The statement.</param>
    /// <returns>The definition.</returns>
    public static SqliteIndexDefinition Parse(string sql)
    {
        // The name of the index and of the table come before the first parenthesis
        var tokens = SqliteToken.Split(sql);
        var group = tokens.FindIndex(t => t.IsGroup);
        var inner = tokens[group].Text[1..^1];
        var keys = new List<string>();
        var start = 0;
        foreach (var comma in SqliteToken.Split(inner).Where(t => t.Is(",")))
        {
            keys.Add(ReadKey(inner[start..comma.Start]));
            start = comma.End;
        }

        keys.Add(ReadKey(inner[start..]));

        var condition =
            group + 1 < tokens.Count && tokens[group + 1].Is("WHERE")
                ? SqlExpressionText.StripParentheses(sql[tokens[group + 2].Start..tokens[^1].End])
                : null;
        return new SqliteIndexDefinition(keys, condition);
    }

    /// <summary>
    /// Determines whether two expressions are the same but for white space, comments, quotes around names and the case of
    /// words.
    /// </summary>
    /// <param name="left">The first expression.</param>
    /// <param name="right">The second expression.</param>
    /// <returns><c>true</c> if they are; otherwise, <c>false</c>.</returns>
    public static bool IsSameExpression(string? left, string? right)
    {
        if (left is null || right is null)
        {
            return left == right;
        }

        var (l, r) = (SqliteToken.Split(left, group: false), SqliteToken.Split(right, group: false));
        return l.Count == r.Count
            && l.Zip(r)
                .All(t =>
                    t.First.Text == t.Second.Text
                    || (
                        !IsValue(t.First)
                        && !IsValue(t.Second)
                        && t.First.Name.Equals(t.Second.Name, StringComparison.OrdinalIgnoreCase)
                    )
                );
    }

    /// <summary>
    /// Gets the collation that is written after a column.
    /// </summary>
    /// <param name="keyNumber">The number of the key, from 0.</param>
    /// <returns>The collation, or null when the index has the one of the column.</returns>
    public string? GetCollation(int keyNumber)
    {
        var tokens = SqliteToken.Split(Keys[keyNumber]);
        return tokens.Count == 3 && tokens[1].Is("COLLATE") ? tokens[2].Name : null;
    }

    private static bool IsValue(SqliteToken token) => token.Text.Contains('\'', StringComparison.Ordinal);

    private static string ReadKey(string text)
    {
        var tokens = SqliteToken.Split(text);
        var last = tokens[^1].Is("ASC") || tokens[^1].Is("DESC") ? tokens.Count - 2 : tokens.Count - 1;
        return text[tokens[0].Start..tokens[last].End];
    }
}

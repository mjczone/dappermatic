using MJCZone.DapperMatic.Models;

namespace MJCZone.DapperMatic.Providers.Sqlite;

/// <summary>
/// The definition of a column, or a constraint of the table, in a SQLite table definition.
/// </summary>
internal sealed class SqliteTableItem
{
    private static readonly string[] ConstraintKeywords = ["CONSTRAINT", "PRIMARY", "UNIQUE", "CHECK", "FOREIGN"];

    // What can follow the type of a column
    private static readonly string[] ColumnKeywords =
    [
        "CONSTRAINT",
        "PRIMARY",
        "NOT",
        "NULL",
        "UNIQUE",
        "CHECK",
        "DEFAULT",
        "COLLATE",
        "REFERENCES",
        "GENERATED",
        "AS",
    ];

    /// <summary>
    /// Initializes a new instance of the <see cref="SqliteTableItem"/> class.
    /// </summary>
    /// <param name="text">The text of the column or the constraint.</param>
    public SqliteTableItem(string text)
    {
        Text = text;
        var first = SqliteToken.Split(text).FirstOrDefault();
        ColumnName = first is null || ConstraintKeywords.Any(first.Is) ? null : first.Name;
    }

    /// <summary>
    /// Gets the text of the column or the constraint.
    /// </summary>
    public string Text { get; private set; }

    /// <summary>
    /// Gets the name of the column, or null for a constraint of the table.
    /// </summary>
    public string? ColumnName { get; }

    /// <summary>
    /// Gets the type of the column without its length, or an empty string for a column without a type.
    /// </summary>
    /// <param name="arguments">The numbers in parentheses after the type, such as a length.</param>
    /// <returns>The type.</returns>
    public string GetColumnType(out int[] arguments)
    {
        var tokens = SqliteToken.Split(Text);
        var typeTokens = tokens[1..FindTypeEnd(tokens)];
        arguments =
        [
            .. typeTokens
                .Where(t => t.IsGroup)
                .SelectMany(t => t.Text[1..^1].Split(','))
                .Select(a => int.TryParse(a, out var number) ? number : (int?)null)
                .OfType<int>(),
        ];
        return string.Join(' ', typeTokens.Where(t => !t.IsGroup).Select(t => t.Name));
    }

    /// <summary>
    /// Changes the type of the column.
    /// </summary>
    /// <param name="sqlType">The new type.</param>
    public void SetColumnType(string sqlType)
    {
        var tokens = SqliteToken.Split(Text);
        Replace(tokens[0].End, tokens[FindTypeEnd(tokens) - 1].End, $" {sqlType}");
    }

    /// <summary>
    /// Adds a clause at the end, before a comment.
    /// </summary>
    /// <param name="clause">The clause.</param>
    public void AddClause(string clause)
    {
        var end = SqliteToken.Split(Text)[^1].End;
        Replace(end, end, $" {clause}");
    }

    /// <summary>
    /// Puts another clause in the place of one.
    /// </summary>
    /// <param name="clause">The clause, as <see cref="GetClauses"/> returned it since the last change.</param>
    /// <param name="replacement">The other clause.</param>
    public void ReplaceClause(SqliteClause clause, string replacement) =>
        Replace(clause.Start, clause.End, replacement);

    /// <summary>
    /// Drops a clause.
    /// </summary>
    /// <param name="clause">The clause.</param>
    public void DropClause(SqliteClause clause)
    {
        Replace(clause.Start, clause.End, string.Empty);
    }

    /// <summary>
    /// Renames a constraint.
    /// </summary>
    /// <param name="clause">The constraint.</param>
    /// <param name="quotedName">The new name, in quotes.</param>
    public void RenameClause(SqliteClause clause, string quotedName)
    {
        if (clause.NameToken is { } name)
        {
            Replace(name.Start, name.End, quotedName);
        }
        else
        {
            Replace(clause.Start, clause.Start, $"CONSTRAINT {quotedName} ");
        }
    }

    /// <summary>
    /// Reads the constraints and the other clauses.
    /// </summary>
    /// <returns>The clauses.</returns>
    public List<SqliteClause> GetClauses()
    {
        var tokens = SqliteToken.Split(Text);
        var clauses = new List<SqliteClause>();
        for (var i = ColumnName is null ? 0 : FindTypeEnd(tokens); i < tokens.Count; )
        {
            clauses.Add(ReadClause(tokens, ref i));
        }

        return clauses;
    }

    // See: https://www.sqlite.org/syntax/column-constraint.html and https://www.sqlite.org/syntax/table-constraint.html
    private static SqliteClause ReadClause(List<SqliteToken> tokens, ref int index)
    {
        var i = index;
        var start = tokens[i].Start;
        SqliteToken? name = null;
        while (Is("CONSTRAINT") && i + 1 < tokens.Count)
        {
            name = tokens[i + 1];
            i += 2;
        }

        var type = SqliteClauseType.Other;
        DmOrderedColumn[] columns = [];
        string? expression = null;
        string? collation = null;
        var isDescending = false;
        var isAutoIncrement = false;
        var isStored = false;
        string? referencedTableName = null;
        DmOrderedColumn[] referencedColumns = [];
        DmForeignKeyAction? onDelete = null;
        DmForeignKeyAction? onUpdate = null;
        if (Skip("PRIMARY", "KEY"))
        {
            type = SqliteClauseType.PrimaryKey;
            // AUTOINCREMENT can also be in the parentheses
            isAutoIncrement =
                i < tokens.Count
                && tokens[i].IsGroup
                && SqliteToken.Split(tokens[i].Text[1..^1]).Any(t => t.Is("AUTOINCREMENT"));
            columns = ReadColumns();
            isDescending = Skip("DESC");
            _ = isDescending || Skip("ASC");
            SkipOnConflict();
            isAutoIncrement |= Skip("AUTOINCREMENT");
        }
        else if (Skip("NOT", "NULL"))
        {
            type = SqliteClauseType.NotNull;
            SkipOnConflict();
        }
        else if (Skip("NULL"))
        {
            type = SqliteClauseType.Null;
            SkipOnConflict();
        }
        else if (Skip("UNIQUE"))
        {
            type = SqliteClauseType.Unique;
            columns = ReadColumns();
            SkipOnConflict();
        }
        else if (Skip("CHECK"))
        {
            type = SqliteClauseType.Check;
            expression = ReadText();
            SkipOnConflict();
        }
        else if (Skip("DEFAULT"))
        {
            type = SqliteClauseType.Default;
            var sign =
                Skip("-") ? "-"
                : Skip("+") ? "+"
                : string.Empty;
            expression = sign + ReadText();
        }
        else if (Skip("COLLATE"))
        {
            type = SqliteClauseType.Collate;
            collation = i < tokens.Count ? tokens[i++].Name : null;
        }
        else if (Is("FOREIGN") || Is("REFERENCES"))
        {
            type = SqliteClauseType.ForeignKey;
            if (Skip("FOREIGN", "KEY"))
            {
                columns = ReadColumns();
            }

            if (Skip("REFERENCES"))
            {
                referencedTableName = i < tokens.Count ? tokens[i++].Name : null;
                referencedColumns = ReadColumns();
                ReadForeignKeyOptions();
            }
        }
        else if (Skip("GENERATED", "ALWAYS", "AS") || Skip("AS"))
        {
            type = SqliteClauseType.Generated;
            expression = ReadText();
            isStored = Skip("STORED");
            _ = isStored || Skip("VIRTUAL");
        }
        else
        {
            i++;
        }

        index = i = Math.Min(i, tokens.Count);
        return new SqliteClause(type, start, tokens[i - 1].End, name)
        {
            Columns = columns,
            Expression = expression,
            IsDescending = isDescending,
            IsAutoIncrement = isAutoIncrement,
            IsStored = isStored,
            Collation = collation,
            ReferencedTableName = referencedTableName,
            ReferencedColumns = referencedColumns,
            OnDelete = onDelete,
            OnUpdate = onUpdate,
        };

        bool Is(string keyword) => i < tokens.Count && tokens[i].Is(keyword);

        bool Skip(params string[] keywords)
        {
            if (!keywords.Select((k, n) => i + n < tokens.Count && tokens[i + n].Is(k)).All(k => k))
            {
                return false;
            }

            i += keywords.Length;
            return true;
        }

        string? ReadText() => i < tokens.Count ? tokens[i++].Text : null;

        DmOrderedColumn[] ReadColumns()
        {
            return i < tokens.Count && tokens[i].IsGroup ? SplitColumns(tokens[i++].Text[1..^1]) : [];
        }

        void SkipOnConflict()
        {
            if (Skip("ON", "CONFLICT"))
            {
                i++;
            }
        }

        void ReadForeignKeyOptions()
        {
            while (true)
            {
                if (Skip("ON", "DELETE"))
                {
                    onDelete = ReadAction();
                }
                else if (Skip("ON", "UPDATE"))
                {
                    onUpdate = ReadAction();
                }
                else if (Skip("MATCH"))
                {
                    i++;
                }
                else if (Skip("DEFERRABLE") || Skip("NOT", "DEFERRABLE"))
                {
                    _ = Skip("INITIALLY", "DEFERRED") || Skip("INITIALLY", "IMMEDIATE");
                }
                else
                {
                    return;
                }
            }
        }

        DmForeignKeyAction ReadAction()
        {
            var length = Is("SET") || Is("NO") ? 2 : 1;
            var action = string.Join(' ', tokens.Skip(i).Take(length).Select(t => t.Text));
            i += length;
            return action.ToForeignKeyAction();
        }
    }

    // The name of each column, and whether it is descending
    private static DmOrderedColumn[] SplitColumns(string columns)
    {
        var orderedColumns = new List<DmOrderedColumn>();
        var isFirst = true;
        foreach (var token in SqliteToken.Split(columns))
        {
            if (isFirst)
            {
                orderedColumns.Add(new DmOrderedColumn(token.Name));
            }
            else if (token.Is("DESC"))
            {
                orderedColumns[^1].Order = DmColumnOrder.Descending;
            }

            isFirst = token.Is(",");
        }

        return [.. orderedColumns];
    }

    private static int FindTypeEnd(List<SqliteToken> tokens)
    {
        var end = tokens.FindIndex(1, t => ColumnKeywords.Any(t.Is));
        return end < 0 ? tokens.Count : end;
    }

    // Without a space, what comes before and after could become one word
    private void Replace(int start, int end, string text)
    {
        var before = Text[..start];
        var after = Text[end..];
        if (text.Length == 0)
        {
            before = before.TrimEnd(' ');
        }

        var needsSpace = after.Length > 0 && !char.IsWhiteSpace(after[0]) && !text.EndsWith(' ');
        Text = $"{before}{text}{(needsSpace ? " " : string.Empty)}{after}";
    }
}

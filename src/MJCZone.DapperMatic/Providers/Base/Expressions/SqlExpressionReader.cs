using MJCZone.DapperMatic.Models;

namespace MJCZone.DapperMatic.Providers.Base.Expressions;

/// <summary>
/// Reads the SQL of one database. What it does not know for certain is refused with a <see cref="SqlTranslationException"/>.
/// </summary>
/// <param name="columns">The columns of the table.</param>
internal abstract partial class SqlExpressionReader(IReadOnlyList<DmColumn> columns)
{
    /// <summary>
    /// Gets whether LIKE distinguishes A from a, or null when that depends on the collation.
    /// </summary>
    protected internal virtual bool? LikeMatchesCase => null;

    /// <summary>
    /// Gets a value indicating whether the division of two whole numbers gives a whole number.
    /// </summary>
    protected virtual bool DividesIntegers => true;

    /// <summary>
    /// Gets the precision and scale of a decimal type that is written without them, or null when it has no limit.
    /// </summary>
    protected virtual (int Precision, int Scale)? DefaultDecimal => null;

    /// <summary>
    /// Gets a value indicating whether a type such as char(5) adds spaces to a shorter text.
    /// </summary>
    protected virtual bool PadsFixedLength => true;

    /// <summary>
    /// Gets a value indicating whether a cast uses the length or the precision of the type.
    /// </summary>
    protected virtual bool RoundsInCasts => true;

    /// <summary>
    /// Gets a value indicating whether || joins texts.
    /// </summary>
    protected virtual bool JoinsWithBars => true;

    /// <summary>
    /// Reads a condition.
    /// </summary>
    /// <param name="sql">The SQL.</param>
    /// <returns>The condition.</returns>
    public SqlExpression ReadCondition(string sql) => ToCondition(ReadAll(sql));

    /// <summary>
    /// Reads an expression.
    /// </summary>
    /// <param name="sql">The SQL.</param>
    /// <returns>The expression.</returns>
    public SqlExpression ReadValue(string sql) => ReadAll(sql);

    /// <summary>
    /// Reads the default of a column.
    /// </summary>
    /// <param name="sql">The SQL.</param>
    /// <param name="column">The column.</param>
    /// <returns>The default, as the kind of the column.</returns>
    public SqlExpression ReadDefault(string sql, DmColumn column)
    {
        var kind = GetKind(column);
        var value = ReadAll(sql);
        return value switch
        {
            SqlExpression.Literal { Kind: SqlValueKind.Integer } number when kind == SqlValueKind.Text => number with
            {
                Kind = kind,
            },
            SqlExpression.Literal => ToKind(value, kind),
            SqlExpression.Function { Name: SqlFunction.Now or SqlFunction.UtcNow } now when kind == SqlValueKind.Date =>
                now with
                {
                    Name = now.Name == SqlFunction.Now ? SqlFunction.Today : SqlFunction.UtcToday,
                    Kind = SqlValueKind.Date,
                },
            SqlExpression.Function { Name: SqlFunction.Now or SqlFunction.UtcNow } now
                when kind is SqlValueKind.DateTime or SqlValueKind.DateTimeOffset => now with
            {
                Kind = kind,
            },
            SqlExpression.Function { Name: SqlFunction.NewGuid } when kind == SqlValueKind.Text => value,
            SqlExpression.Function { Name: SqlFunction.Today or SqlFunction.UtcToday }
                when kind == SqlValueKind.DateTime => value,
            _ => RequireKind(value, kind),
        };
    }

    /// <summary>
    /// Reads the expression of a generated column.
    /// </summary>
    /// <param name="sql">The SQL.</param>
    /// <param name="column">The column.</param>
    /// <returns>The expression.</returns>
    public SqlExpression ReadGenerated(string sql, DmColumn column)
    {
        var value = ReadAll(sql);
        if (value.Changes)
        {
            throw new SqlTranslationException("a generated column cannot use a value that changes");
        }

        return value is SqlExpression.Literal ? ToKind(value, GetKind(column)) : RequireKind(value, GetKind(column));
    }

    /// <summary>
    /// Gets the kind of the values of a column.
    /// </summary>
    /// <param name="column">The column.</param>
    /// <returns>The kind.</returns>
    protected internal static SqlValueKind GetKind(DmColumn column)
    {
        var type = column.DotnetType?.OrUnderlyingTypeIfNullable();
        return type switch
        {
            _ when type == typeof(bool) => SqlValueKind.Boolean,
            _ when type == typeof(string) || type == typeof(char) => SqlValueKind.Text,
            // The other databases have no whole numbers of this size, so the column becomes a decimal there
            _ when type == typeof(decimal) || type == typeof(ulong) => SqlValueKind.Decimal,
            _ when type == typeof(double) || type == typeof(float) || type == typeof(Half) => SqlValueKind.Float,
            _ when type == typeof(Guid) => SqlValueKind.Guid,
            _ when type == typeof(DateTime) => SqlValueKind.DateTime,
            _ when type == typeof(DateTimeOffset) => SqlValueKind.DateTimeOffset,
            _ when type == typeof(DateOnly) => SqlValueKind.Date,
            _ when type == typeof(TimeOnly) || type == typeof(TimeSpan) => SqlValueKind.Time,
            _ when type == typeof(System.Text.Json.JsonDocument) => SqlValueKind.Json,
            _ when type == typeof(byte)
                    || type == typeof(sbyte)
                    || type == typeof(short)
                    || type == typeof(ushort)
                    || type == typeof(int)
                    || type == typeof(uint)
                    || type == typeof(long) => SqlValueKind.Integer,
            _ => SqlValueKind.Unknown,
        };
    }

    /// <summary>
    /// Reads an expression with every operator.
    /// </summary>
    /// <returns>The expression.</returns>
    protected SqlExpression ReadExpression()
    {
        var left = ReadAnd();
        while (Skip("OR"))
        {
            left = Or(ToCondition(left), ToCondition(ReadAnd()));
        }

        return left;
    }

    /// <summary>
    /// Reads an expression with the operators that calculate, but without comparisons.
    /// </summary>
    /// <returns>The expression.</returns>
    protected virtual SqlExpression ReadSum()
    {
        var left = ReadProduct();
        while (Current.Is("+") || Current.Is("-") || (JoinsWithBars && Current.Is("||")))
        {
            var symbol = Next().Text;
            var right = ReadProduct();
            left = symbol switch
            {
                "||" => Concat(left, right),
                "+" => Add(left, right),
                _ => Calculate(SqlOperator.Subtract, left, right),
            };
        }

        return left;
    }

    /// <summary>
    /// Reads an expression with the operators that multiply and divide.
    /// </summary>
    /// <returns>The expression.</returns>
    protected virtual SqlExpression ReadProduct()
    {
        var left = ReadSigned();
        while (true)
        {
            if (Skip("*"))
            {
                left = Calculate(SqlOperator.Multiply, left, ReadSigned());
            }
            else if (Skip("/"))
            {
                left = Divide(left, ReadSigned());
            }
            else if (Skip("%"))
            {
                left = Calculate(SqlOperator.Modulo, left, ReadSigned());
            }
            else
            {
                return left;
            }
        }
    }

    /// <summary>
    /// Reads a value, possibly with a sign.
    /// </summary>
    /// <returns>The expression.</returns>
    protected SqlExpression ReadSigned()
    {
        if (Skip("+"))
        {
            return ReadSigned();
        }

        return Skip("-") ? Negate(ReadSigned()) : ReadPostfix(ReadPrimary());
    }

    /// <summary>
    /// Reads what this database writes after a value, such as ::text on PostgreSQL.
    /// </summary>
    /// <param name="value">The value.</param>
    /// <returns>The value with what comes after it.</returns>
    protected virtual SqlExpression ReadPostfix(SqlExpression value) => value;

    /// <summary>
    /// Reads the right side of a comparison that only this database has, such as = ANY (ARRAY[...]).
    /// </summary>
    /// <param name="left">The left side.</param>
    /// <returns>The comparison, or null if it is another one.</returns>
    protected virtual SqlExpression? ReadOwnComparison(SqlExpression left) => null;

    /// <summary>
    /// Reads a word that is a value of its own in this database, such as CURRENT_TIMESTAMP.
    /// </summary>
    /// <param name="word">The word, in small letters.</param>
    /// <returns>The value, or null if the word is none.</returns>
    protected virtual SqlExpression? ReadWord(string word) => null;

    /// <summary>
    /// Reads a function whose arguments are not ordinary ones, such as CONVERT(date, x). The parenthesis is read already.
    /// </summary>
    /// <param name="name">The name, in small letters.</param>
    /// <returns>The expression, or null if the function is an ordinary one. Then nothing was read.</returns>
    protected virtual SqlExpression? ReadSpecialFunction(string name)
    {
        if (name != "cast")
        {
            return null;
        }

        var value = ReadExpression();
        Expect("AS");
        var type = ReadType();
        Expect(")");
        return Cast(value, type);
    }

    /// <summary>
    /// Reads a function that is not the same in every database.
    /// </summary>
    /// <param name="name">The name, in small letters.</param>
    /// <param name="arguments">The arguments.</param>
    /// <returns>The expression, or null if this database has no such function, or DapperMatic does not know it.</returns>
    protected virtual SqlExpression? ReadFunction(string name, IReadOnlyList<SqlExpression> arguments) => null;

    /// <summary>
    /// Reads an expression that is only known as a whole.
    /// </summary>
    /// <param name="sql">The SQL.</param>
    /// <returns>The expression, or null if it is another one.</returns>
    protected virtual SqlExpression? ReadKnown(string sql) => null;

    /// <summary>
    /// Reads expressions with commas between them.
    /// </summary>
    /// <param name="end">The symbol after the last one.</param>
    /// <returns>The expressions.</returns>
    protected List<SqlExpression> ReadList(string end)
    {
        var items = new List<SqlExpression>();
        if (Skip(end))
        {
            return items;
        }

        items.Add(ReadExpression());
        while (Skip(","))
        {
            items.Add(ReadExpression());
        }

        Expect(end);
        return items;
    }

    private SqlExpression ReadAll(string sql)
    {
        if (ReadKnown(sql) is { } known)
        {
            return known;
        }

        _tokens = Split(sql);
        _position = 0;
        var expression = ReadExpression();
        return Current.Type == SqlExpressionTokenType.End ? expression : throw Unexpected();
    }

    private SqlExpression ReadAnd()
    {
        var left = ReadNot();
        while (Skip("AND"))
        {
            left = new SqlExpression.Binary(
                SqlOperator.And,
                ToCondition(left),
                ToCondition(ReadNot()),
                SqlValueKind.Condition
            );
        }

        return left;
    }

    private SqlExpression ReadNot() => Skip("NOT") ? new SqlExpression.Not(ToCondition(ReadNot())) : ReadComparison();

    private SqlExpression ReadComparison()
    {
        var left = ReadSum();
        if (ReadOwnComparison(left) is { } own)
        {
            return own;
        }

        if (Skip("IS"))
        {
            var isNot = Skip("NOT");
            Expect("NULL");
            return new SqlExpression.IsNull(left, isNot);
        }

        SqlOperator? comparison =
            Current.Type == SqlExpressionTokenType.Symbol
                ? Current.Text switch
                {
                    "=" or "==" => SqlOperator.Equal,
                    "<>" or "!=" => SqlOperator.NotEqual,
                    "<" => SqlOperator.Less,
                    "<=" => SqlOperator.LessOrEqual,
                    ">" => SqlOperator.Greater,
                    ">=" => SqlOperator.GreaterOrEqual,
                    _ => null,
                }
                : null;
        if (comparison is { } op)
        {
            Next();
            return Compare(op, left, ReadSum());
        }

        var not = (Peek(1).Is("LIKE") || Peek(1).Is("IN") || Peek(1).Is("BETWEEN")) && Skip("NOT");
        if (Skip("LIKE"))
        {
            var like = Like(left, ReadSum());
            return not ? new SqlExpression.Not(like) : like;
        }

        if (Skip("IN"))
        {
            Expect("(");
            return In(left, ReadList(")"), not);
        }

        if (Skip("BETWEEN"))
        {
            var from = ReadSum();
            Expect("AND");
            var between = new SqlExpression.Binary(
                SqlOperator.And,
                Compare(SqlOperator.GreaterOrEqual, left, from),
                Compare(SqlOperator.LessOrEqual, left, ReadSum()),
                SqlValueKind.Condition
            );
            return not ? new SqlExpression.Not(between) : between;
        }

        return left;
    }

    private SqlExpression ReadPrimary()
    {
        if (Skip("("))
        {
            var inner = ReadExpression();
            Expect(")");
            return inner;
        }

        if (Current.Is("CASE"))
        {
            Next();
            return ReadCase();
        }

        var token = Next();
        switch (token.Type)
        {
            case SqlExpressionTokenType.Text:
                return new SqlExpression.Literal(token.Text, SqlValueKind.Text);
            case SqlExpressionTokenType.Number:
                return ReadNumber(token.Text);
            case SqlExpressionTokenType.Word or SqlExpressionTokenType.Name when Skip("("):
                return ReadCall(token.Text.ToLowerInvariant());
            case SqlExpressionTokenType.Word or SqlExpressionTokenType.Name:
                if (
                    columns.FirstOrDefault(c => c.ColumnName.Equals(token.Text, StringComparison.OrdinalIgnoreCase)) is
                    { } column
                )
                {
                    return new SqlExpression.Column(
                        column.ColumnName,
                        GetKind(column),
                        column.Length is > 0 and < int.MaxValue ? column.Length : null
                    );
                }

                if (token.Type == SqlExpressionTokenType.Word)
                {
                    var word = token.Text.ToLowerInvariant();
                    return word switch
                        {
                            "null" => new SqlExpression.Literal("NULL", SqlValueKind.Null),
                            "true" => new SqlExpression.Literal("1", SqlValueKind.Boolean),
                            "false" => new SqlExpression.Literal("0", SqlValueKind.Boolean),
                            _ => ReadWord(word),
                        } ?? throw new SqlTranslationException($"DapperMatic does not know '{token.Text}'");
                }

                throw new SqlTranslationException($"the table has no column '{token.Text}'");
            default:
                _position--;
                throw Unexpected();
        }
    }

    private SqlExpression ReadCall(string name)
    {
        if (ReadSpecialFunction(name) is { } special)
        {
            return special;
        }

        var arguments = ReadList(")");
        return ReadFunction(name, arguments)
            ?? ReadSharedFunction(name, arguments)
            ?? throw new SqlTranslationException($"DapperMatic does not translate the function '{name}'");
    }

    private SqlExpression.Case ReadCase()
    {
        var operand = Current.Is("WHEN") ? null : ReadExpression();
        var whens = new List<(SqlExpression Condition, SqlExpression Result)>();
        while (Skip("WHEN"))
        {
            var when = ReadExpression();
            Expect("THEN");
            whens.Add(
                (operand is null ? ToCondition(when) : Compare(SqlOperator.Equal, operand, when), ReadExpression())
            );
        }

        var otherwise = Skip("ELSE") ? ReadExpression() : null;
        Expect("END");

        var results = Unify(
            [.. whens.Select(w => w.Result), .. otherwise is null ? [] : new[] { otherwise }],
            out var kind
        );
        return new SqlExpression.Case(
            [.. whens.Select((w, i) => (w.Condition, results[i]))],
            otherwise is null ? null : results[^1],
            kind
        );
    }
}

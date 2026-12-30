using MJCZone.DapperMatic.Models;
using MJCZone.DapperMatic.Providers.Base.Expressions;

namespace MJCZone.DapperMatic.Providers.PostgreSql;

/// <summary>
/// Reads the SQL of PostgreSQL.
/// </summary>
/// <param name="columns">The columns of the table.</param>
internal sealed class PostgreSqlExpressionReader(IReadOnlyList<DmColumn> columns) : SqlExpressionReader(columns)
{
    /// <inheritdoc/>
    protected internal override bool? LikeMatchesCase => true;

    /// <inheritdoc/>
    protected override SqlExpression ReadPostfix(SqlExpression value)
    {
        while (true)
        {
            if (Skip("::"))
            {
                value = Cast(value, ReadType());
            }
            else if (Current.Is("AT") && value is SqlExpression.Function { Name: SqlFunction.Now })
            {
                Expect("AT");
                Expect("TIME");
                Expect("ZONE");
                value = InUtc(ReadSigned(), value);
            }
            else
            {
                return value;
            }
        }
    }

    /// <inheritdoc/>
    protected override SqlExpression? ReadOwnComparison(SqlExpression left)
    {
        if (Skip("~~"))
        {
            return Like(left, ReadSum());
        }

        if (Skip("!~~"))
        {
            return new SqlExpression.Not(Like(left, ReadSum()));
        }

        // This is how PostgreSQL stores IN and NOT IN
        var isNot = Current.Is("<>") && Peek(1).Is("ALL");
        if (!isNot && !(Current.Is("=") && Peek(1).Is("ANY")))
        {
            return null;
        }

        Next();
        Next();
        Expect("(");
        var isInner = Skip("(");
        Expect("ARRAY");
        Expect("[");
        var items = ReadList("]");
        if (isInner)
        {
            Expect(")");
        }

        if (Skip("::"))
        {
            Next();
            Skip("varying");
            Expect("[");
            Expect("]");
        }

        Expect(")");
        return In(left, items, isNot);
    }

    /// <inheritdoc/>
    protected override SqlExpression? ReadWord(string word) =>
        word switch
        {
            "current_timestamp" => Call(SqlFunction.Now, SqlValueKind.DateTimeOffset),
            "localtimestamp" => Call(SqlFunction.Now, SqlValueKind.DateTime),
            "current_date" => Call(SqlFunction.Today, SqlValueKind.Date),
            _ => null,
        };

    /// <inheritdoc/>
    protected override SqlExpression? ReadSpecialFunction(string name)
    {
        switch (name)
        {
            case "extract":
                var part = Next().Text.ToLowerInvariant();
                Expect("FROM");
                var date = ReadExpression();
                Expect(")");
                return DatePart(part, date);
            case "trim" when Current.Is("BOTH") || Current.Is("LEADING") || Current.Is("TRAILING"):
                var side = Next().Text.ToLowerInvariant();
                Expect("FROM");
                var text = ReadExpression();
                Expect(")");
                return CallWithText(
                    side switch
                    {
                        "both" => SqlFunction.Trim,
                        "leading" => SqlFunction.TrimStart,
                        _ => SqlFunction.TrimEnd,
                    },
                    SqlValueKind.Text,
                    [text]
                );
            case "substring":
                var arguments = new List<SqlExpression> { ReadExpression() };
                if (Skip("FROM"))
                {
                    arguments.Add(ReadExpression());
                    if (Skip("FOR"))
                    {
                        arguments.Add(ReadExpression());
                    }

                    Expect(")");
                }
                else
                {
                    Expect(",");
                    arguments.AddRange(ReadList(")"));
                }

                return Substring(arguments);
            default:
                return base.ReadSpecialFunction(name);
        }
    }

    /// <inheritdoc/>
    protected override SqlExpression? ReadFunction(string name, IReadOnlyList<SqlExpression> arguments) =>
        (name, arguments.Count) switch
        {
            ("now" or "transaction_timestamp" or "current_timestamp", _) => Call(
                SqlFunction.Now,
                SqlValueKind.DateTimeOffset
            ),
            ("localtimestamp", 1) => Call(SqlFunction.Now, SqlValueKind.DateTime),
            ("timezone", 2) when arguments[1] is SqlExpression.Function { Name: SqlFunction.Now } => InUtc(
                arguments[0],
                arguments[1]
            ),
            ("gen_random_uuid" or "uuid_generate_v4", 0) => Call(SqlFunction.NewGuid, SqlValueKind.Guid),
            ("length" or "char_length" or "character_length", 1) => CallWithText(
                SqlFunction.Length,
                SqlValueKind.Integer,
                arguments
            ),
            ("octet_length", 1) => CallWithText(SqlFunction.ByteLength, SqlValueKind.Integer, arguments),
            ("btrim", 1) => CallWithText(SqlFunction.Trim, SqlValueKind.Text, arguments),
            ("substr", _) => Substring(arguments),
            ("left", 2) => Left(arguments),
            ("concat", _) => ConcatWithoutNulls(arguments),
            ("date_part", 2) when arguments[0] is SqlExpression.Literal part => DatePart(
                part.Text.ToLowerInvariant(),
                arguments[1]
            ),
            _ => null,
        };

    private static SqlExpression InUtc(SqlExpression zone, SqlExpression now) =>
        zone is SqlExpression.Literal { Kind: SqlValueKind.Text } name
        && name.Text.Equals("utc", StringComparison.OrdinalIgnoreCase)
        && now.Kind == SqlValueKind.DateTimeOffset
            ? Call(SqlFunction.UtcNow, SqlValueKind.DateTime)
            : throw new SqlTranslationException("DapperMatic translates only the time zone UTC");
}

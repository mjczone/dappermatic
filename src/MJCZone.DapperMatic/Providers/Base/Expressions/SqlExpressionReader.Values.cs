using System.Globalization;
using System.Text.RegularExpressions;

namespace MJCZone.DapperMatic.Providers.Base.Expressions;

internal abstract partial class SqlExpressionReader
{
    /// <summary>
    /// Creates a call of a function.
    /// </summary>
    /// <param name="function">The function.</param>
    /// <param name="kind">The kind of the result.</param>
    /// <param name="arguments">The arguments.</param>
    /// <returns>The call.</returns>
    protected static SqlExpression Call(SqlFunction function, SqlValueKind kind, params SqlExpression[] arguments) =>
        new SqlExpression.Function(function, arguments, kind);

    /// <summary>
    /// Creates a call of a function that takes one text.
    /// </summary>
    /// <param name="function">The function.</param>
    /// <param name="kind">The kind of the result.</param>
    /// <param name="arguments">The arguments.</param>
    /// <returns>The call, or null if there is not exactly one argument.</returns>
    protected static SqlExpression? CallWithText(
        SqlFunction function,
        SqlValueKind kind,
        IReadOnlyList<SqlExpression> arguments
    ) => arguments.Count == 1 ? Call(function, kind, RequireKind(arguments[0], SqlValueKind.Text)) : null;

    /// <summary>
    /// Creates a call that takes a part of a text.
    /// </summary>
    /// <param name="arguments">The text, the first character, and possibly the number of characters.</param>
    /// <returns>The call.</returns>
    protected static SqlExpression Substring(IReadOnlyList<SqlExpression> arguments)
    {
        // Each database has its own rule for a start before the first character
        if (
            arguments.Count < 2
            || arguments.Count > 3
            || arguments[1] is not SqlExpression.Literal { Kind: SqlValueKind.Integer } start
            || start.Text.StartsWith('-')
            || start.Text == "0"
            || (arguments.Count == 3 && !IsPositive(arguments[2]))
        )
        {
            throw new SqlTranslationException(
                "a part of a text needs a first character and a length that are numbers above 0"
            );
        }

        return Call(
            SqlFunction.Substring,
            SqlValueKind.Text,
            [RequireKind(arguments[0], SqlValueKind.Text), .. arguments.Skip(1)]
        );
    }

    /// <summary>
    /// Creates a call that takes the first characters of a text.
    /// </summary>
    /// <param name="arguments">The text and the number of characters.</param>
    /// <returns>The call, or null if there are not two arguments.</returns>
    protected static SqlExpression? Left(IReadOnlyList<SqlExpression> arguments) =>
        arguments.Count == 2
            ? Substring([arguments[0], new SqlExpression.Literal("1", SqlValueKind.Integer), arguments[1]])
            : null;

    /// <summary>
    /// Creates a call that takes a part of a date.
    /// </summary>
    /// <param name="part">The part, in small letters.</param>
    /// <param name="date">The date.</param>
    /// <returns>The call, or null if DapperMatic does not know the part.</returns>
    protected static SqlExpression? DatePart(string part, SqlExpression date)
    {
        SqlFunction? function = part switch
        {
            "year" => SqlFunction.Year,
            "month" => SqlFunction.Month,
            "day" or "dayofmonth" => SqlFunction.Day,
            _ => null,
        };
        if (function is null)
        {
            return null;
        }

        return date.Kind is SqlValueKind.Date or SqlValueKind.DateTime
            ? Call(function.Value, SqlValueKind.Integer, date)
            : throw new SqlTranslationException($"the {part} needs a date without an offset");
    }

    /// <summary>
    /// Joins texts, where a null counts as an empty text.
    /// </summary>
    /// <param name="texts">The texts.</param>
    /// <returns>The joined text, or null if there are no texts.</returns>
    protected static SqlExpression? ConcatWithoutNulls(IReadOnlyList<SqlExpression> texts) =>
        texts.Count == 0
            ? null
            : texts
                .Select(t =>
                    t is SqlExpression.Literal { Kind: SqlValueKind.Text }
                        ? t
                        : Call(
                            SqlFunction.Coalesce,
                            SqlValueKind.Text,
                            RequireKind(t, SqlValueKind.Text),
                            new SqlExpression.Literal(string.Empty, SqlValueKind.Text)
                        )
                )
                .Aggregate(Concat);

    /// <summary>
    /// Joins two texts.
    /// </summary>
    /// <param name="left">The text at the start.</param>
    /// <param name="right">The text at the end.</param>
    /// <returns>The joined text.</returns>
    protected static SqlExpression Concat(SqlExpression left, SqlExpression right) =>
        left.Kind == SqlValueKind.Text && right.Kind == SqlValueKind.Text
            ? new SqlExpression.Binary(SqlOperator.Concat, left, right, SqlValueKind.Text)
            : throw new SqlTranslationException("only texts can be joined without a cast");

    /// <summary>
    /// Adds two values.
    /// </summary>
    /// <param name="left">The value before the plus.</param>
    /// <param name="right">The value after the plus.</param>
    /// <returns>The sum.</returns>
    protected virtual SqlExpression Add(SqlExpression left, SqlExpression right) =>
        Calculate(SqlOperator.Add, left, right);

    /// <summary>
    /// Divides two numbers.
    /// </summary>
    /// <param name="left">The number to divide.</param>
    /// <param name="right">The number to divide by.</param>
    /// <returns>The result.</returns>
    protected virtual SqlExpression Divide(SqlExpression left, SqlExpression right) =>
        left.Kind != SqlValueKind.Integer || right.Kind != SqlValueKind.Integer
            ? Calculate(SqlOperator.Divide, left, right)
        : DividesIntegers ? Calculate(SqlOperator.DivideIntegers, left, right)
        : throw new SqlTranslationException("only this database keeps the decimals when it divides whole numbers");

    /// <summary>
    /// Calculates with two numbers.
    /// </summary>
    /// <param name="op">The operator.</param>
    /// <param name="left">The number before the operator.</param>
    /// <param name="right">The number after the operator.</param>
    /// <returns>The result.</returns>
    protected static SqlExpression Calculate(SqlOperator op, SqlExpression left, SqlExpression right)
    {
        if (!left.IsNumber || !right.IsNumber)
        {
            throw new SqlTranslationException("a calculation needs numbers on both sides");
        }

        // PostgreSQL writes the cast that the other databases make by themselves
        (left, right) = (WithoutNeedlessCast(left, right), WithoutNeedlessCast(right, left));
        var kind =
            left.Kind == SqlValueKind.Float || right.Kind == SqlValueKind.Float ? SqlValueKind.Float
            : left.Kind == SqlValueKind.Decimal || right.Kind == SqlValueKind.Decimal ? SqlValueKind.Decimal
            : SqlValueKind.Integer;
        return op is SqlOperator.Modulo or SqlOperator.DivideIntegers && kind != SqlValueKind.Integer
            ? throw new SqlTranslationException("a division with a remainder is translated for whole numbers only")
            : new SqlExpression.Binary(op, left, right, kind);
    }

    /// <summary>
    /// Tests whether a value is one of a list.
    /// </summary>
    /// <param name="operand">The value.</param>
    /// <param name="items">The list.</param>
    /// <param name="isNot">Whether the value must not be in the list.</param>
    /// <returns>The test.</returns>
    protected static SqlExpression In(SqlExpression operand, IReadOnlyList<SqlExpression> items, bool isNot) =>
        items.Count == 0
            ? throw new SqlTranslationException("a list is empty")
            : new SqlExpression.In(operand, [.. items.Select(i => Match(operand, i).Right)], isNot);

    /// <summary>
    /// Compares two values.
    /// </summary>
    /// <param name="op">The operator.</param>
    /// <param name="left">The value before the operator.</param>
    /// <param name="right">The value after the operator.</param>
    /// <returns>The comparison.</returns>
    protected static SqlExpression Compare(SqlOperator op, SqlExpression left, SqlExpression right)
    {
        // A text without bytes has no characters either
        if (
            left is SqlExpression.Function { Name: SqlFunction.ByteLength } bytes
            && right is SqlExpression.Literal { Text: "0", Kind: SqlValueKind.Integer }
        )
        {
            left = bytes with { Name = SqlFunction.Length };
        }

        (left, right) = Match(left, right);
        return new SqlExpression.Binary(op, left, right, SqlValueKind.Condition);
    }

    /// <summary>
    /// Matches a text with a pattern.
    /// </summary>
    /// <param name="left">The text.</param>
    /// <param name="pattern">The pattern.</param>
    /// <returns>The comparison.</returns>
    protected virtual SqlExpression Like(SqlExpression left, SqlExpression pattern)
    {
        if (Current.Is("ESCAPE"))
        {
            throw new SqlTranslationException("DapperMatic does not translate LIKE with ESCAPE");
        }

        if (
            pattern is not SqlExpression.Literal { Kind: SqlValueKind.Text } text
            || text.Text.Contains('\\', StringComparison.Ordinal)
        )
        {
            throw new SqlTranslationException("the pattern of LIKE must be a text without a backslash");
        }

        return new SqlExpression.Binary(
            SqlOperator.Like,
            RequireKind(left, SqlValueKind.Text),
            pattern,
            SqlValueKind.Condition
        );
    }

    /// <summary>
    /// Gives a value of the kind that is needed, or refuses it.
    /// </summary>
    /// <param name="value">The value.</param>
    /// <param name="kind">The kind.</param>
    /// <returns>The value, as that kind.</returns>
    protected static SqlExpression RequireKind(SqlExpression value, SqlValueKind kind) =>
        kind == SqlValueKind.Unknown || value.Kind == SqlValueKind.Unknown
            ? throw new SqlTranslationException("DapperMatic does not translate values of this type")
        : value.Kind == kind
        || value.Kind == SqlValueKind.Null
        || (value.Kind == SqlValueKind.Integer && kind is SqlValueKind.Decimal or SqlValueKind.Float && value.IsNumber)
        || (value.Kind == SqlValueKind.Decimal && kind == SqlValueKind.Float)
        || (value.Kind == SqlValueKind.Float && kind == SqlValueKind.Decimal)
        || (value.Kind == SqlValueKind.Condition && kind == SqlValueKind.Boolean)
            ? value
        : value is SqlExpression.Literal ? ToKind(value, kind)
        : throw new SqlTranslationException($"a value of the kind {value.Kind} is used where {kind} is needed");

    /// <summary>
    /// Gives a value that is written out as another kind.
    /// </summary>
    /// <param name="value">The value.</param>
    /// <param name="kind">The kind.</param>
    /// <returns>The value, as that kind.</returns>
    protected static SqlExpression ToKind(SqlExpression value, SqlValueKind kind)
    {
        if (value is not SqlExpression.Literal literal || value.Kind == kind || value.Kind == SqlValueKind.Null)
        {
            return value;
        }

        if (kind == SqlValueKind.Unknown)
        {
            throw new SqlTranslationException("DapperMatic does not translate values of this type");
        }

        var text = literal.Text.Trim();
        var isText = literal.Kind == SqlValueKind.Text;
        string? converted = kind switch
        {
            SqlValueKind.Boolean when isText || literal.Kind == SqlValueKind.Integer => text.ToLowerInvariant() switch
            {
                "1" => "1",
                "0" => "0",
                "true" or "t" when isText => "1",
                "false" or "f" when isText => "0",
                _ => null,
            },
            SqlValueKind.Integer when literal.Kind == SqlValueKind.Boolean => text,
            SqlValueKind.Integer
            or SqlValueKind.Decimal
            or SqlValueKind.Float when (isText || literal.IsNumber) && Number().IsMatch(text) => kind
                != SqlValueKind.Integer
            || !text.Contains('.', StringComparison.Ordinal)
                ? text
            : WithoutZeros().Match(text) is { Success: true } whole ? whole.Groups["whole"].Value
            : null,
            SqlValueKind.Guid when isText && Guid.TryParse(text, out var id) => id.ToString("D"),
            SqlValueKind.Date
                when isText
                    && DateText().Match(text) is { Success: true } date
                    && date.Groups["time"].Value.All(c => c is '0' or ':' or '.') => date.Groups["date"].Value,
            SqlValueKind.DateTime when isText && DateText().Match(text) is { Success: true } date => date.Groups[
                "time"
            ].Success
                ? $"{date.Groups["date"].Value} {date.Groups["time"].Value}"
                : $"{date.Groups["date"].Value} 00:00:00",
            SqlValueKind.Time when isText && TimeText().IsMatch(text) => text,
            SqlValueKind.Json when isText => literal.Text,
            _ => null,
        };
        return converted is null
            ? throw new SqlTranslationException($"'{literal.Text}' is used where {kind} is needed")
            : new SqlExpression.Literal(converted, kind);
    }

    /// <summary>
    /// Reads the name of a type.
    /// </summary>
    /// <returns>The kind of its values, its length or precision, and its scale. A length of -1 has no limit.</returns>
    protected (SqlValueKind Kind, int? Precision, int? Scale) ReadType()
    {
        if (Current.Type != SqlExpressionTokenType.Word && Current.Type != SqlExpressionTokenType.Name)
        {
            throw Unexpected();
        }

        var name = Next().Text.ToLowerInvariant();
        if ((name == "character" && Skip("varying")) || (name == "double" && Skip("precision")))
        {
            name = name == "double" ? name : "varchar";
        }

        while (Skip("."))
        {
            name = Next().Text.ToLowerInvariant();
        }

        int? precision = null;
        int? scale = null;
        if (Skip("("))
        {
            precision = Skip("max") ? -1 : ReadInteger();
            scale = Skip(",") ? ReadInteger() : null;
            Expect(")");
        }

        var hasOffset = Skip("with", "time", "zone");
        _ = Skip("without", "time", "zone");
        if (Skip("charset") || Skip("character", "set"))
        {
            Next();
        }

        if (Skip("["))
        {
            throw new SqlTranslationException("DapperMatic does not translate arrays");
        }

        var kind = name switch
        {
            "int"
            or "integer"
            or "bigint"
            or "smallint"
            or "tinyint"
            or "int2"
            or "int4"
            or "int8"
            or "signed"
            or "unsigned" => SqlValueKind.Integer,
            "decimal" or "numeric" => SqlValueKind.Decimal,
            "float" or "real" or "double" or "float4" or "float8" => SqlValueKind.Float,
            "varchar" or "nvarchar" or "text" or "ntext" => SqlValueKind.Text,
            "char" or "nchar" or "character" or "bpchar" when !PadsFixedLength => SqlValueKind.Text,
            "bit" or "bool" or "boolean" => SqlValueKind.Boolean,
            "date" => SqlValueKind.Date,
            "time" when !hasOffset => SqlValueKind.Time,
            "datetimeoffset" or "timestamptz" => SqlValueKind.DateTimeOffset,
            "timestamp" when hasOffset => SqlValueKind.DateTimeOffset,
            "datetime" or "datetime2" or "smalldatetime" or "timestamp" => SqlValueKind.DateTime,
            "uuid" or "uniqueidentifier" => SqlValueKind.Guid,
            "json" or "jsonb" => SqlValueKind.Json,
            _ => SqlValueKind.Unknown,
        };
        if (!RoundsInCasts)
        {
            return (kind, null, null);
        }

        if (kind == SqlValueKind.Decimal && precision is null && DefaultDecimal is { } standard)
        {
            (precision, scale) = standard;
        }

        return (kind, precision, scale ?? (kind == SqlValueKind.Decimal && precision is not null ? 0 : null));
    }

    /// <summary>
    /// Converts a value to a type.
    /// </summary>
    /// <param name="value">The value.</param>
    /// <param name="type">The type.</param>
    /// <returns>The value, with a cast only when it needs one.</returns>
    protected virtual SqlExpression Cast(SqlExpression value, (SqlValueKind Kind, int? Precision, int? Scale) type)
    {
        var (kind, precision, scale) = type;
        if (value.Kind == SqlValueKind.Null)
        {
            return value;
        }

        if (value is SqlExpression.Literal { Kind: SqlValueKind.Text } text)
        {
            // A type of the application itself is one with names for its values, or one based on a text
            return kind == SqlValueKind.Unknown ? value
                : kind == SqlValueKind.Text
                    ? precision is > 0 && text.Text.Length > precision
                            ? text with
                            {
                                Text = text.Text[..precision.Value],
                            }
                        : value
                : ToKind(value, kind);
        }

        if (
            value.Kind == kind
            && kind
                is SqlValueKind.Integer
                    or SqlValueKind.Float
                    or SqlValueKind.Boolean
                    or SqlValueKind.Date
                    or SqlValueKind.DateTime
        )
        {
            return value;
        }

        return (value.Kind, kind) switch
        {
            (SqlValueKind.Text, SqlValueKind.Text) => precision is null or <= 0
            || (value is SqlExpression.Column { Length: { } length } && length <= precision)
                ? value
                : Left([value, new SqlExpression.Literal(Invariant(precision.Value), SqlValueKind.Integer)])!,
            (SqlValueKind.Integer, SqlValueKind.Text) when precision is null or < 0 or > 19 => new SqlExpression.Cast(
                value,
                kind
            ),
            (SqlValueKind.Decimal, SqlValueKind.Decimal) when precision is null => value,
            (SqlValueKind.Float, SqlValueKind.Decimal) when precision is null => throw new SqlTranslationException(
                "databases round a floating-point number in their own way"
            ),
            (
                SqlValueKind.Integer
                    or SqlValueKind.Decimal
                    or SqlValueKind.Float,
                SqlValueKind.Decimal
                    or SqlValueKind.Float
            ) => value is SqlExpression.Literal && precision is null
                ? ToKind(value, kind)
                : new SqlExpression.Cast(value, kind, precision, scale),
            (SqlValueKind.Integer, SqlValueKind.Boolean) when value is SqlExpression.Literal => ToKind(value, kind),
            (SqlValueKind.Integer, SqlValueKind.Boolean) when value is SqlExpression.Case choice =>
                new SqlExpression.Case(
                    [.. choice.Whens.Select(w => (w.Condition, RequireKind(w.Result, kind)))],
                    choice.Else is null ? null : RequireKind(choice.Else, kind),
                    kind
                ),
            (SqlValueKind.DateTime, SqlValueKind.Date) => value switch
            {
                SqlExpression.Function { Name: SqlFunction.Now } => Call(SqlFunction.Today, kind),
                SqlExpression.Function { Name: SqlFunction.UtcNow } => Call(SqlFunction.UtcToday, kind),
                _ => new SqlExpression.Cast(value, kind),
            },
            _ => throw new SqlTranslationException(
                $"databases do not convert {value.Kind} to {(kind == SqlValueKind.Unknown ? "this type" : kind)} in the same way"
            ),
        };
    }

    private static SqlExpression ToCondition(SqlExpression value) =>
        value.Kind switch
        {
            SqlValueKind.Condition or SqlValueKind.Boolean => value,
            SqlValueKind.Integer => Compare(
                SqlOperator.NotEqual,
                value,
                new SqlExpression.Literal("0", SqlValueKind.Integer)
            ),
            _ => throw new SqlTranslationException("a condition is needed, not a value"),
        };

    // SQL Server writes a list as comparisons with OR
    private static SqlExpression Or(SqlExpression left, SqlExpression right)
    {
        static SqlExpression.In? AsList(SqlExpression e) =>
            e switch
            {
                SqlExpression.In { IsNot: false, Operand: SqlExpression.Column } list => list,
                SqlExpression.Binary
                {
                    Operator: SqlOperator.Equal,
                    Left: SqlExpression.Column column,
                    Right: SqlExpression.Literal value,
                } => new SqlExpression.In(column, [value], false),
                _ => null,
            };

        return AsList(left) is { } a && AsList(right) is { } b && a.Operand == b.Operand
            ? new SqlExpression.In(a.Operand, [.. a.Items, .. b.Items], false)
            : new SqlExpression.Binary(SqlOperator.Or, left, right, SqlValueKind.Condition);
    }

    private static SqlExpression Negate(SqlExpression value) =>
        value switch
        {
            SqlExpression.Literal { IsNumber: true } literal => literal with
            {
                Text = literal.Text.StartsWith('-') ? literal.Text[1..] : $"-{literal.Text}",
            },
            { IsNumber: true } => new SqlExpression.Negation(value),
            _ => throw new SqlTranslationException("only a number can have a sign"),
        };

    // Gives both sides the same kind. A value that is written out follows the other side.
    private static (SqlExpression Left, SqlExpression Right) Match(SqlExpression left, SqlExpression right)
    {
        if (left is SqlExpression.Literal && right is not SqlExpression.Literal)
        {
            var (other, literal) = Match(right, left);
            return (literal, other);
        }

        if (
            left.Kind is SqlValueKind.Unknown or SqlValueKind.Json
            || right.Kind is SqlValueKind.Unknown or SqlValueKind.Json
        )
        {
            throw new SqlTranslationException("DapperMatic does not translate comparisons of values of this type");
        }

        // PostgreSQL has one function for the current time, and the other side decides what it gives
        if (left is SqlExpression.Function { Name: SqlFunction.Now } now && right.Kind == SqlValueKind.DateTime)
        {
            left = now with { Kind = right.Kind };
        }
        else if (
            right is SqlExpression.Function { Name: SqlFunction.Now } alsoNow
            && left.Kind == SqlValueKind.DateTime
        )
        {
            right = alsoNow with { Kind = left.Kind };
        }

        if (left.IsNumber && right.IsNumber)
        {
            return (WithoutNeedlessCast(left, right), WithoutNeedlessCast(right, left));
        }

        if (left.Kind != right.Kind && right is SqlExpression.Literal && !left.IsNumber)
        {
            right = ToKind(right, left.Kind);
        }
        else if (left.IsNumber && right is SqlExpression.Literal { Kind: SqlValueKind.Text } text)
        {
            right = ToKind(
                right,
                text.Text.Contains('.', StringComparison.Ordinal) ? SqlValueKind.Decimal : SqlValueKind.Integer
            );
            return (left, right);
        }

        return left.Kind == right.Kind || right.Kind == SqlValueKind.Null
            ? (left, right)
            : throw new SqlTranslationException(
                $"databases do not compare {left.Kind} with {right.Kind} in the same way"
            );
    }

    private static SqlExpression WithoutNeedlessCast(SqlExpression value, SqlExpression other) =>
        value is SqlExpression.Cast { Kind: SqlValueKind.Decimal or SqlValueKind.Float, Precision: null } cast
        && cast.Operand.IsNumber
        && other is not SqlExpression.Cast
        && other.Kind == cast.Kind
            ? cast.Operand
            : value;

    private static List<SqlExpression> Unify(IReadOnlyList<SqlExpression> values, out SqlValueKind kind)
    {
        var kinds = values
            .Where(v => v is not SqlExpression.Literal)
            .DefaultIfEmpty(values.FirstOrDefault(v => v.Kind != SqlValueKind.Null) ?? values[0])
            .Concat(values.Where(v => v.IsNumber))
            .Select(v => v.Kind == SqlValueKind.Condition ? SqlValueKind.Boolean : v.Kind)
            .Where(k => k != SqlValueKind.Null)
            .ToHashSet();
        kind =
            kinds.Count == 1 ? kinds.First()
            : kinds.Count > 1 && kinds.All(k => k is SqlValueKind.Integer or SqlValueKind.Decimal or SqlValueKind.Float)
                ? kinds.Contains(SqlValueKind.Float) ? SqlValueKind.Float
                    : SqlValueKind.Decimal
            : kinds.Count == 2 && kinds.Contains(SqlValueKind.Boolean) && kinds.Contains(SqlValueKind.Integer)
                ? SqlValueKind.Boolean
            : throw new SqlTranslationException("the possible results are of different kinds");
        var unified = kind;
        return
        [
            .. values.Select(v =>
                v.IsNumber && unified is SqlValueKind.Decimal or SqlValueKind.Float ? v : RequireKind(v, unified)
            ),
        ];
    }

    private static SqlExpression? ReadSharedFunction(string name, IReadOnlyList<SqlExpression> arguments)
    {
        switch (name)
        {
            case "coalesce" when arguments.Count > 0:
                return new SqlExpression.Function(SqlFunction.Coalesce, Unify(arguments, out var kind), kind);
            case "nullif" when arguments.Count == 2:
                var (value, other) = Match(arguments[0], arguments[1]);
                return Call(SqlFunction.NullIf, value.Kind, value, other);
            case "upper":
                return CallWithText(SqlFunction.Upper, SqlValueKind.Text, arguments);
            case "lower":
                return CallWithText(SqlFunction.Lower, SqlValueKind.Text, arguments);
            case "trim":
                return CallWithText(SqlFunction.Trim, SqlValueKind.Text, arguments);
            case "ltrim":
                return CallWithText(SqlFunction.TrimStart, SqlValueKind.Text, arguments);
            case "rtrim":
                return CallWithText(SqlFunction.TrimEnd, SqlValueKind.Text, arguments);
            case "replace" when arguments.Count == 3:
                return Call(
                    SqlFunction.Replace,
                    SqlValueKind.Text,
                    [.. arguments.Select(a => RequireKind(a, SqlValueKind.Text))]
                );
            case "abs" or "floor" or "ceiling" or "ceil" when arguments.Count == 1 && arguments[0].IsNumber:
                return Call(
                    name switch
                    {
                        "abs" => SqlFunction.Abs,
                        "floor" => SqlFunction.Floor,
                        _ => SqlFunction.Ceiling,
                    },
                    arguments[0].Kind,
                    arguments[0]
                );
            case "round"
                when arguments.Count is 1 or 2
                    && arguments[0].IsNumber
                    && (
                        arguments.Count == 1
                        || (
                            arguments[1] is SqlExpression.Literal { Kind: SqlValueKind.Integer } digits
                            && !digits.Text.StartsWith('-')
                        )
                    ):
                return Call(
                    SqlFunction.Round,
                    arguments[0].Kind,
                    arguments[0],
                    arguments.Count == 2 ? arguments[1] : new SqlExpression.Literal("0", SqlValueKind.Integer)
                );
            default:
                return null;
        }
    }

    private static SqlExpression.Literal ReadNumber(string text)
    {
        if (text.Contains('e', StringComparison.OrdinalIgnoreCase))
        {
            var number = double.Parse(text, NumberStyles.Float, CultureInfo.InvariantCulture)
                .ToString("R", CultureInfo.InvariantCulture);
            return number.Contains('E', StringComparison.Ordinal)
                ? throw new SqlTranslationException("a number has an exponent")
                : new SqlExpression.Literal(number, SqlValueKind.Float);
        }

        // SQL Server writes a large whole number with a point after it
        text = text.TrimEnd('.');
        return new SqlExpression.Literal(
            text.StartsWith('.') ? $"0{text}" : text,
            text.Contains('.', StringComparison.Ordinal) ? SqlValueKind.Decimal : SqlValueKind.Integer
        );
    }

    private int ReadInteger() =>
        Current.Type == SqlExpressionTokenType.Number
        && int.TryParse(Current.Text, NumberStyles.None, CultureInfo.InvariantCulture, out var number)
            ? Next().Text.Length > 0
                ? number
                : 0
            : throw Unexpected();

    private static bool IsPositive(SqlExpression value) =>
        value is SqlExpression.Literal { Kind: SqlValueKind.Integer } number
        && !number.Text.StartsWith('-')
        && number.Text != "0";

    private static string Invariant(int number) => number.ToString(CultureInfo.InvariantCulture);

    [GeneratedRegex(@"^-?\d+(?:\.\d+)?\z")]
    private static partial Regex Number();

    [GeneratedRegex(@"^(?<whole>-?\d+)\.0+\z")]
    private static partial Regex WithoutZeros();

    [GeneratedRegex(@"^(?<date>\d{4}-\d{2}-\d{2})(?:[ T](?<time>\d{2}:\d{2}:\d{2}(?:\.\d{1,7})?))?\z")]
    private static partial Regex DateText();

    [GeneratedRegex(@"^\d{2}:\d{2}:\d{2}(?:\.\d{1,7})?\z")]
    private static partial Regex TimeText();
}

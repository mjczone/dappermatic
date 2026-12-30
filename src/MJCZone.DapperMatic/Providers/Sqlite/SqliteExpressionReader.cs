using MJCZone.DapperMatic.Models;
using MJCZone.DapperMatic.Providers.Base.Expressions;

namespace MJCZone.DapperMatic.Providers.Sqlite;

/// <summary>
/// Reads the SQL of SQLite.
/// </summary>
/// <param name="columns">The columns of the table.</param>
internal sealed class SqliteExpressionReader(IReadOnlyList<DmColumn> columns) : SqlExpressionReader(columns)
{
    /// <inheritdoc/>
    protected internal override bool? LikeMatchesCase => false;

    /// <inheritdoc/>
    protected override string NameQuotes => "\"[`";

    /// <inheritdoc/>
    protected override bool PadsFixedLength => false;

    /// <inheritdoc/>
    protected override bool RoundsInCasts => false;

    /// <inheritdoc/>
    protected override SqlExpression? ReadKnown(string sql)
    {
        static string Compact(string text) =>
            string.Concat(SqlExpressionText.StripParentheses(text).Where(c => !char.IsWhiteSpace(c)))
                .ToLowerInvariant();

        return Compact(sql) == Compact(CommonProviderDefaultExpressions.NewGuid(DbProviderType.Sqlite))
            ? Call(SqlFunction.NewGuid, SqlValueKind.Guid)
            : null;
    }

    /// <inheritdoc/>
    /// <remarks>
    /// SQLite stores 3.00 in a decimal column as a whole number, and leaves out the remainder when it divides two of them.
    /// </remarks>
    protected override SqlExpression Divide(SqlExpression left, SqlExpression right) =>
        (left.Kind == SqlValueKind.Integer && right.Kind == SqlValueKind.Integer) || HasDecimals(left) || HasDecimals(right)
            ? base.Divide(left, right)
            : throw new SqlTranslationException("SQLite leaves out the remainder when both numbers happen to be whole");

    /// <inheritdoc/>
    protected override SqlExpression Cast(SqlExpression value, (SqlValueKind Kind, int? Precision, int? Scale) type) =>
        (value, type.Kind) switch
        {
            // The parts of a date are texts until they are cast
            (SqlExpression.Function { Kind: SqlValueKind.Unknown } part, SqlValueKind.Integer) => part with
            {
                Kind = type.Kind,
            },

            // A whole number stays one, also when the type has decimals
            (_, SqlValueKind.Decimal) when value.Kind == SqlValueKind.Integer => value,
            _ => base.Cast(value, type),
        };

    /// <inheritdoc/>
    protected override SqlExpression? ReadWord(string word) =>
        word switch
        {
            "current_timestamp" => Call(SqlFunction.UtcNow, SqlValueKind.DateTime),
            "current_date" => Call(SqlFunction.UtcToday, SqlValueKind.Date),
            _ => null,
        };

    /// <inheritdoc/>
    protected override SqlExpression? ReadFunction(string name, IReadOnlyList<SqlExpression> arguments)
    {
        var texts = arguments
            .Select(a => a is SqlExpression.Literal { Kind: SqlValueKind.Text } text ? text.Text : null)
            .ToList();
        switch (name)
        {
            case "datetime" when texts is ["now"] or ["now", "utc"]:
                return Call(SqlFunction.UtcNow, SqlValueKind.DateTime);
            case "datetime" when texts is ["now", "localtime"]:
                return Call(SqlFunction.Now, SqlValueKind.DateTime);
            case "date" when texts is ["now"]:
                return Call(SqlFunction.UtcToday, SqlValueKind.Date);
            case "date" when texts is ["now", "localtime"]:
                return Call(SqlFunction.Today, SqlValueKind.Date);
            case "date" when arguments.Count == 1 && arguments[0].Kind is SqlValueKind.Date or SqlValueKind.DateTime:
                return Cast(arguments[0], (SqlValueKind.Date, null, null));
            case "strftime" when texts is ["%Y-%m-%d %H:%M:%f" or "%Y-%m-%d %H:%M:%S", "now"]:
                return Call(SqlFunction.UtcNow, SqlValueKind.DateTime);
            case "strftime" when arguments.Count == 2 && texts[0] is "%Y" or "%m" or "%d":
                var part = texts[0] switch
                {
                    "%Y" => "year",
                    "%m" => "month",
                    _ => "day",
                };
                return DatePart(part, arguments[1]) is SqlExpression.Function function
                    ? function with
                    {
                        Kind = SqlValueKind.Unknown,
                    }
                    : null;
            case "ifnull" when arguments.Count == 2:
                return Call(
                    SqlFunction.Coalesce,
                    arguments[0].Kind,
                    arguments[0],
                    RequireKind(arguments[1], arguments[0].Kind)
                );
            case "length":
                return CallWithText(SqlFunction.Length, SqlValueKind.Integer, arguments);
            case "substr" or "substring":
                return Substring(arguments);
            default:
                return null;
        }
    }

    // Whether SQLite calculates with decimals, whatever the values of the columns are
    private static bool HasDecimals(SqlExpression value) =>
        value switch
        {
            { Kind: SqlValueKind.Float } => true,
            SqlExpression.Literal { IsNumber: true } number => number.Text.Contains('.', StringComparison.Ordinal),
            SqlExpression.Binary or SqlExpression.Negation => value.Parts.Any(HasDecimals),
            _ => false,
        };
}

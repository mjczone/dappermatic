using System.Text.RegularExpressions;
using MJCZone.DapperMatic.Models;
using MJCZone.DapperMatic.Providers.Base.Expressions;

namespace MJCZone.DapperMatic.Providers.MySql;

/// <summary>
/// Reads the SQL of MySQL and MariaDB.
/// </summary>
/// <param name="columns">The columns of the table.</param>
internal sealed partial class MySqlExpressionReader(IReadOnlyList<DmColumn> columns) : SqlExpressionReader(columns)
{
    /// <inheritdoc/>
    protected override string NameQuotes => "`";

    /// <inheritdoc/>
    protected override bool HasBackslashEscapes => true;

    /// <inheritdoc/>
    protected override bool DividesIntegers => false;

    /// <inheritdoc/>
    protected override (int Precision, int Scale)? DefaultDecimal => (10, 0);

    /// <inheritdoc/>
    protected override bool PadsFixedLength => false;

    /// <inheritdoc/>
    protected override bool JoinsWithBars => false;

    /// <inheritdoc/>
    protected override int GetTextPrefixLength(string sql, int position) => CharacterSet().Match(sql, position).Length;

    /// <inheritdoc/>
    protected override SqlExpression ReadProduct()
    {
        var left = base.ReadProduct();
        while (Current.Is("MOD") || Current.Is("DIV"))
        {
            var op = Next().Is("MOD") ? SqlOperator.Modulo : SqlOperator.DivideIntegers;
            var right = ReadSigned();
            left =
                left.Kind == SqlValueKind.Integer && right.Kind == SqlValueKind.Integer
                    ? Calculate(op, left, right)
                    : throw new SqlTranslationException("DIV and MOD are translated for whole numbers only");
        }

        return left;
    }

    /// <inheritdoc/>
    protected override SqlExpression? ReadWord(string word) =>
        word switch
        {
            "current_timestamp" or "localtime" or "localtimestamp" => Call(SqlFunction.Now, SqlValueKind.DateTime),
            "utc_timestamp" => Call(SqlFunction.UtcNow, SqlValueKind.DateTime),
            "current_date" => Call(SqlFunction.Today, SqlValueKind.Date),
            "utc_date" => Call(SqlFunction.UtcToday, SqlValueKind.Date),
            _ => null,
        };

    /// <inheritdoc/>
    protected override SqlExpression? ReadFunction(string name, IReadOnlyList<SqlExpression> arguments) =>
        (name, arguments.Count) switch
        {
            ("current_timestamp" or "now" or "localtime" or "localtimestamp", 0 or 1) => Call(
                SqlFunction.Now,
                SqlValueKind.DateTime
            ),
            ("utc_timestamp", 0 or 1) => Call(SqlFunction.UtcNow, SqlValueKind.DateTime),
            ("curdate" or "current_date", 0) => Call(SqlFunction.Today, SqlValueKind.Date),
            ("utc_date", 0) => Call(SqlFunction.UtcToday, SqlValueKind.Date),
            ("uuid", 0) => Call(SqlFunction.NewGuid, SqlValueKind.Guid),
            ("ifnull", 2) => Call(
                SqlFunction.Coalesce,
                arguments[0].Kind,
                arguments[0],
                RequireKind(arguments[1], arguments[0].Kind)
            ),
            ("char_length" or "character_length", 1) => CallWithText(
                SqlFunction.Length,
                SqlValueKind.Integer,
                arguments
            ),
            ("length" or "octet_length", 1) => CallWithText(SqlFunction.ByteLength, SqlValueKind.Integer, arguments),
            ("ucase", 1) => CallWithText(SqlFunction.Upper, SqlValueKind.Text, arguments),
            ("lcase", 1) => CallWithText(SqlFunction.Lower, SqlValueKind.Text, arguments),
            ("substr" or "substring", _) => Substring(arguments),
            ("left", 2) => Left(arguments),
            ("concat", _) when arguments.Count > 0 => arguments
                .Select(a => RequireKind(a, SqlValueKind.Text))
                .Aggregate(Concat),
            ("year" or "month" or "day" or "dayofmonth", 1) => DatePart(name, arguments[0]),
            _ => null,
        };

    // Such as _utf8mb4 before a text
    [GeneratedRegex(@"\G(?<!\w)_\w+(?=')")]
    private static partial Regex CharacterSet();
}

using MJCZone.DapperMatic.Models;
using MJCZone.DapperMatic.Providers.Base.Expressions;

namespace MJCZone.DapperMatic.Providers.SqlServer;

/// <summary>
/// Reads the SQL of SQL Server.
/// </summary>
/// <param name="columns">The columns of the table.</param>
internal sealed class SqlServerExpressionReader(IReadOnlyList<DmColumn> columns) : SqlExpressionReader(columns)
{
    /// <inheritdoc/>
    protected override string NameQuotes => "[\"";

    /// <inheritdoc/>
    protected override (int Precision, int Scale)? DefaultDecimal => (18, 0);

    /// <inheritdoc/>
    protected override bool JoinsWithBars => false;

    /// <inheritdoc/>
    protected override int GetTextPrefixLength(string sql, int position) =>
        sql[position] is 'N' or 'n' && position + 1 < sql.Length && sql[position + 1] == '\'' ? 1 : 0;

    /// <inheritdoc/>
    protected override SqlExpression Add(SqlExpression left, SqlExpression right) =>
        left.Kind == SqlValueKind.Text && right.Kind == SqlValueKind.Text ? Concat(left, right) : base.Add(left, right);

    /// <inheritdoc/>
    protected override SqlExpression Like(SqlExpression left, SqlExpression pattern) =>
        pattern is SqlExpression.Literal text && text.Text.Contains('[', StringComparison.Ordinal)
            ? throw new SqlTranslationException("only SQL Server has [ ] in the pattern of LIKE")
            : base.Like(left, pattern);

    /// <inheritdoc/>
    protected override SqlExpression Cast(SqlExpression value, (SqlValueKind Kind, int? Precision, int? Scale) type) =>
        // A cast to a text without a length keeps 30 characters
        base.Cast(value, type.Kind == SqlValueKind.Text && type.Precision is null ? (type.Kind, 30, null) : type);

    /// <inheritdoc/>
    protected override SqlExpression? ReadWord(string word) =>
        word == "current_timestamp" ? Call(SqlFunction.Now, SqlValueKind.DateTime) : null;

    /// <inheritdoc/>
    protected override SqlExpression? ReadSpecialFunction(string name)
    {
        if (name == "convert")
        {
            var type = ReadType();
            Expect(",");
            var value = ReadExpression();
            if (Current.Is(","))
            {
                throw new SqlTranslationException("only SQL Server has CONVERT with a style");
            }

            Expect(")");
            return Cast(value, type);
        }

        if (name == "datepart")
        {
            var part = Next().Text.ToLowerInvariant();
            Expect(",");
            var date = ReadExpression();
            Expect(")");
            return DatePart(part, date)
                ?? throw new SqlTranslationException($"DapperMatic does not translate the {part} of a date");
        }

        return base.ReadSpecialFunction(name);
    }

    /// <inheritdoc/>
    protected override SqlExpression? ReadFunction(string name, IReadOnlyList<SqlExpression> arguments) =>
        (name, arguments.Count) switch
        {
            ("getdate" or "sysdatetime", 0) => Call(SqlFunction.Now, SqlValueKind.DateTime),
            ("sysdatetimeoffset", 0) => Call(SqlFunction.Now, SqlValueKind.DateTimeOffset),
            ("getutcdate" or "sysutcdatetime", 0) => Call(SqlFunction.UtcNow, SqlValueKind.DateTime),
            ("newid" or "newsequentialid", 0) => Call(SqlFunction.NewGuid, SqlValueKind.Guid),
            ("isnull", 2) => Call(
                SqlFunction.Coalesce,
                arguments[0].Kind,
                arguments[0],
                RequireKind(arguments[1], arguments[0].Kind)
            ),
            ("len", 1) => CallWithText(SqlFunction.Length, SqlValueKind.Integer, arguments),
            ("substring", 3) => Substring(arguments),
            ("left", 2) => Left(arguments),
            ("concat", _) => ConcatWithoutNulls(arguments),
            ("year" or "month" or "day", 1) => DatePart(name, arguments[0]),
            _ => null,
        };
}

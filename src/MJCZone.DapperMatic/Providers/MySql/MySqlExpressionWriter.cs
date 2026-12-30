using System.Text.RegularExpressions;
using MJCZone.DapperMatic.Providers.Base.Expressions;

namespace MJCZone.DapperMatic.Providers.MySql;

/// <summary>
/// Writes expressions in the SQL of MySQL and MariaDB.
/// </summary>
/// <param name="quoteName">Puts the quotes of the database around a name.</param>
internal sealed partial class MySqlExpressionWriter(Func<string, string> quoteName) : SqlExpressionWriter(quoteName)
{
    /// <inheritdoc/>
    protected override DbProviderType ProviderType => DbProviderType.MySql;

    /// <inheritdoc/>
    protected override bool AllowsChangesInChecks => false;

    /// <inheritdoc/>
    public override string WriteDefault(SqlExpression value, string columnType)
    {
        // Only the current time needs no parentheses. Its digits must be those of the column.
        if (
            value is SqlExpression.Function { Name: SqlFunction.Now or SqlFunction.UtcNow } now
            && (now.Name == SqlFunction.Now || now.Kind == SqlValueKind.DateTimeOffset)
        )
        {
            return $"CURRENT_TIMESTAMP{Digits().Match(columnType).Value}";
        }

        var sql = base.WriteDefault(value, columnType);
        return value is SqlExpression.Literal && TypesWithoutLiteralDefault().IsMatch(columnType) ? $"({sql})" : sql;
    }

    /// <inheritdoc/>
    protected override string Text(string text) =>
        text.Contains('\\', StringComparison.Ordinal)
            ? throw new SqlTranslationException(
                "the meaning of a backslash in a text depends on the settings of the server"
            )
            : base.Text(text);

    /// <inheritdoc/>
    protected override string Concat(SqlExpression.Binary join) =>
        $"CONCAT({string.Join(", ", GetJoined(join).Select(Value))})";

    /// <inheritdoc/>
    protected override string DivideIntegers(SqlExpression.Binary division) =>
        $"{Operand(division.Left)} DIV {Operand(division.Right)}";

    /// <inheritdoc/>
    protected override string Function(SqlExpression.Function function) =>
        function.Name switch
        {
            SqlFunction.Length => Call("CHAR_LENGTH", function),
            SqlFunction.Now => "NOW(6)",
            SqlFunction.UtcNow => "UTC_TIMESTAMP(6)",
            SqlFunction.Today => "CURDATE()",
            SqlFunction.UtcToday => "UTC_DATE()",
            _ => base.Function(function),
        };

    /// <inheritdoc/>
    protected override string Cast(SqlExpression.Cast cast) =>
        // Older versions have no cast to a floating-point number
        cast.Kind == SqlValueKind.Float
            ? $"({Operand(cast.Operand)} + 0e0)"
            : base.Cast(cast);

    /// <inheritdoc/>
    protected override string CastType(SqlExpression.Cast cast) =>
        cast.Kind == SqlValueKind.Text ? "char" : base.CastType(cast);

    [GeneratedRegex(@"\(\d\)")]
    private static partial Regex Digits();

    [GeneratedRegex(@"text|blob|json|geometry", RegexOptions.IgnoreCase)]
    private static partial Regex TypesWithoutLiteralDefault();
}

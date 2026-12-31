using System.Globalization;
using MJCZone.DapperMatic.Models;
using MJCZone.DapperMatic.Providers.Base.Expressions;

namespace MJCZone.DapperMatic.Providers.Sqlite;

/// <summary>
/// Writes expressions in the SQL of SQLite.
/// </summary>
/// <param name="quoteName">Puts the quotes of the database around a name.</param>
internal sealed class SqliteExpressionWriter(Func<string, string> quoteName) : SqlExpressionWriter(quoteName)
{
    /// <inheritdoc/>
    protected internal override bool? LikeMatchesCase => false;

    /// <inheritdoc/>
    protected override DbProviderType ProviderType => DbProviderType.Sqlite;

    /// <inheritdoc/>
    protected override bool AllowsChangesInChecks => false;

    /// <inheritdoc/>
    public override string WriteGenerated(SqlExpression value, DmColumn column, string columnType) =>
        // SQLite keeps every decimal of the result, whatever the type of the column is
        value.Kind
            is SqlValueKind.Decimal
                or SqlValueKind.Float
        && column.Scale is { } scale
        && SqlExpressionReader.GetKind(column) == SqlValueKind.Decimal
            ? Round(Value(value), scale)
            : base.WriteGenerated(value, column, columnType);

    /// <inheritdoc/>
    protected override string Condition(SqlExpression expression) =>
        // SQLite stores a unique identifier as a text, in the case that the application writes
        expression is SqlExpression.Binary or SqlExpression.In
        && expression.Parts.Any(p => p is SqlExpression.Literal { Kind: SqlValueKind.Guid })
            ? throw new SqlTranslationException("SQLite compares unique identifiers as texts, with regard to case")
            : base.Condition(expression);

    /// <inheritdoc/>
    protected override string Divide(SqlExpression.Binary division) =>
        // A decimal without decimals is stored as a whole number, and dividing two of those loses the decimals
        $"CAST({Value(division.Left)} AS REAL) / {Operand(division.Right)}";

    /// <inheritdoc/>
    protected override string Function(SqlExpression.Function function) =>
        function.Name switch
        {
            SqlFunction.ByteLength => throw new SqlTranslationException(
                "older versions of SQLite cannot count the bytes of a text"
            ),
            SqlFunction.Year => Part("%Y", function),
            SqlFunction.Month => Part("%m", function),
            SqlFunction.Day => Part("%d", function),
            // Without an offset, every driver reads it as UTC
            SqlFunction.Now or SqlFunction.UtcNow when function.Kind == SqlValueKind.DateTimeOffset =>
                "strftime('%Y-%m-%d %H:%M:%f', 'now')",
            SqlFunction.Now => "datetime('now', 'localtime')",
            SqlFunction.UtcNow => "datetime('now')",
            SqlFunction.Today => "date('now', 'localtime')",
            SqlFunction.UtcToday => "date('now')",
            _ => base.Function(function),
        };

    /// <inheritdoc/>
    protected override string Cast(SqlExpression.Cast cast) =>
        cast.Kind switch
        {
            SqlValueKind.Decimal when cast.Scale is { } scale => Round(Value(cast.Operand), scale),
            SqlValueKind.Decimal or SqlValueKind.Float => $"CAST({Value(cast.Operand)} AS REAL)",
            SqlValueKind.Text => $"CAST({Value(cast.Operand)} AS TEXT)",
            SqlValueKind.Date => $"date({Value(cast.Operand)})",
            _ => base.Cast(cast),
        };

    private static string Round(string value, int scale) =>
        string.Create(CultureInfo.InvariantCulture, $"ROUND({value}, {scale})");

    private string Part(string format, SqlExpression.Function function) =>
        $"CAST(strftime('{format}', {Value(function.Arguments[0])}) AS INTEGER)";
}

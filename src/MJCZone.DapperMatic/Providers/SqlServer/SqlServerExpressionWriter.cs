using MJCZone.DapperMatic.Models;
using MJCZone.DapperMatic.Providers.Base.Expressions;

namespace MJCZone.DapperMatic.Providers.SqlServer;

/// <summary>
/// Writes expressions in the SQL of SQL Server.
/// </summary>
/// <param name="quoteName">Puts the quotes of the database around a name.</param>
internal sealed class SqlServerExpressionWriter(Func<string, string> quoteName) : SqlExpressionWriter(quoteName)
{
    /// <inheritdoc/>
    protected override DbProviderType ProviderType => DbProviderType.SqlServer;

    /// <inheritdoc/>
    public override string WriteIndexCondition(SqlExpression condition) =>
        IsAllowedInIndex(condition)
            ? base.WriteIndexCondition(condition)
            : throw new SqlTranslationException(
                "SQL Server allows only comparisons of a column with a value in the condition of an index, with AND between them"
            );

    /// <inheritdoc/>
    public override string WriteGenerated(SqlExpression value, DmColumn column, string columnType) =>
        // SQL Server takes the type of the column from the expression
        $"CAST({Value(value)} AS {columnType})";

    /// <inheritdoc/>
    protected override string ConditionAsValue(SqlExpression condition) =>
        $"CAST(CASE WHEN {Condition(condition)} THEN 1 WHEN NOT ({Condition(condition)}) THEN 0 END AS bit)";

    /// <inheritdoc/>
    protected override string Text(string text) => text.All(char.IsAscii) ? base.Text(text) : $"N{base.Text(text)}";

    /// <inheritdoc/>
    protected override string Literal(SqlExpression.Literal literal) =>
        // Without the T, the older date types read the parts in the order of the language
        literal.Kind == SqlValueKind.DateTime
            ? Text(literal.Text.Replace(' ', 'T'))
            : base.Literal(literal);

    /// <inheritdoc/>
    protected override string Pattern(SqlExpression pattern) =>
        pattern is SqlExpression.Literal text
            ? Text(text.Text.Replace("[", "[[]", StringComparison.Ordinal))
            : base.Pattern(pattern);

    /// <inheritdoc/>
    protected override string Concat(SqlExpression.Binary join) => string.Join(" + ", GetJoined(join).Select(Operand));

    /// <inheritdoc/>
    protected override string Function(SqlExpression.Function function) =>
        function.Name switch
        {
            SqlFunction.Length => Call("LEN", function),
            SqlFunction.ByteLength => throw new SqlTranslationException(
                "SQL Server counts the bytes of a text in another way"
            ),
            SqlFunction.Substring when function.Arguments.Count == 2 =>
                $"SUBSTRING({Value(function.Arguments[0])}, {Value(function.Arguments[1])}, 2147483647)",
            SqlFunction.Substring => Call("SUBSTRING", function),
            SqlFunction.Now or SqlFunction.UtcNow when function.Kind == SqlValueKind.DateTimeOffset =>
                "SYSDATETIMEOFFSET()",
            SqlFunction.Now => "SYSDATETIME()",
            SqlFunction.UtcNow => "SYSUTCDATETIME()",
            SqlFunction.Today => "CAST(GETDATE() AS date)",
            SqlFunction.UtcToday => "CAST(GETUTCDATE() AS date)",
            _ => base.Function(function),
        };

    /// <inheritdoc/>
    protected override string CastType(SqlExpression.Cast cast) =>
        cast.Kind switch
        {
            SqlValueKind.Text => "varchar(20)",
            SqlValueKind.Float => "float",
            _ => base.CastType(cast),
        };

    private static bool IsAllowedInIndex(SqlExpression condition) =>
        condition switch
        {
            SqlExpression.Column => true,
            SqlExpression.Binary { Operator: SqlOperator.And } and => IsAllowedInIndex(and.Left)
                && IsAllowedInIndex(and.Right),
            SqlExpression.Binary { Operator: >= SqlOperator.Equal and <= SqlOperator.GreaterOrEqual } comparison =>
                comparison
                    is { Left: SqlExpression.Column, Right: SqlExpression.Literal }
                        or { Left: SqlExpression.Literal, Right: SqlExpression.Column },
            SqlExpression.IsNull test => test.Operand is SqlExpression.Column,
            SqlExpression.In list => !list.IsNot && list.Operand is SqlExpression.Column,
            _ => false,
        };
}

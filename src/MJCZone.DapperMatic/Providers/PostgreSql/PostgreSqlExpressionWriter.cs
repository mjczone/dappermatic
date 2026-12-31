using MJCZone.DapperMatic.Providers.Base.Expressions;

namespace MJCZone.DapperMatic.Providers.PostgreSql;

/// <summary>
/// Writes expressions in the SQL of PostgreSQL.
/// </summary>
/// <param name="quoteName">Puts the quotes of the database around a name.</param>
internal sealed class PostgreSqlExpressionWriter(Func<string, string> quoteName) : SqlExpressionWriter(quoteName)
{
    /// <inheritdoc/>
    protected internal override bool? LikeMatchesCase => true;

    /// <inheritdoc/>
    protected override DbProviderType ProviderType => DbProviderType.PostgreSql;

    /// <inheritdoc/>
    protected override string Condition(SqlExpression expression) =>
        expression.Kind == SqlValueKind.Boolean ? Operand(expression) : base.Condition(expression);

    /// <inheritdoc/>
    protected override string Function(SqlExpression.Function function) =>
        function.Name switch
        {
            // PostgreSQL rounds a floating-point number only to a whole number
            SqlFunction.Round when function.Kind == SqlValueKind.Float =>
                $"CAST(ROUND(CAST({Value(function.Arguments[0])} AS numeric), {Value(function.Arguments[1])}) AS double precision)",
            SqlFunction.Year or SqlFunction.Month or SqlFunction.Day =>
                $"CAST(EXTRACT({function.Name.ToString().ToUpperInvariant()} FROM {Value(function.Arguments[0])}) AS integer)",
            SqlFunction.Now => "CURRENT_TIMESTAMP",
            SqlFunction.UtcNow when function.Kind == SqlValueKind.DateTimeOffset => "CURRENT_TIMESTAMP",
            SqlFunction.UtcNow => "(CURRENT_TIMESTAMP AT TIME ZONE 'UTC')",
            SqlFunction.Today => "CURRENT_DATE",
            SqlFunction.UtcToday => "CAST(CURRENT_TIMESTAMP AT TIME ZONE 'UTC' AS date)",
            _ => base.Function(function),
        };

    /// <inheritdoc/>
    protected override string CastType(SqlExpression.Cast cast) =>
        cast.Kind switch
        {
            SqlValueKind.Text => "text",
            SqlValueKind.Float => "double precision",
            SqlValueKind.Decimal when cast.Precision is null => "numeric",
            _ => base.CastType(cast),
        };
}

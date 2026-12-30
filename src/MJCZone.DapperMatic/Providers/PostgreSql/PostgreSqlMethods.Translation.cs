using System.Text.RegularExpressions;
using MJCZone.DapperMatic.Models;
using MJCZone.DapperMatic.Providers.Base.Expressions;

namespace MJCZone.DapperMatic.Providers.PostgreSql;

public partial class PostgreSqlMethods
{
    /// <inheritdoc/>
    protected internal override bool AllowsGeneratedInGenerated => false;

    /// <inheritdoc/>
    protected internal override int? MaxNameLength => 63;

    /// <inheritdoc/>
    internal override SqlExpressionReader CreateExpressionReader(IReadOnlyList<DmColumn> columns) =>
        new PostgreSqlExpressionReader(columns);

    /// <inheritdoc/>
    internal override SqlExpressionWriter CreateExpressionWriter() => new PostgreSqlExpressionWriter(QuoteName);

    /// <inheritdoc/>
    internal override bool CanBeInKey(string columnType) => !TypesWithoutKey().IsMatch(columnType);

    /// <inheritdoc/>
    internal override string? DescribeOwnBehavior(string columnType) =>
        columnType.ToLowerInvariant() switch
        {
            PostgreSqlTypes.sql_numeric or PostgreSqlTypes.sql_decimal =>
                $"PostgreSQL keeps every digit in {columnType} without a precision",
            PostgreSqlTypes.sql_money => "money has as many as 17 digits before the point",
            _ => null,
        };

    [GeneratedRegex("^(json|xml|point|line|lseg|box|path|polygon|circle)$", RegexOptions.IgnoreCase)]
    private static partial Regex TypesWithoutKey();
}

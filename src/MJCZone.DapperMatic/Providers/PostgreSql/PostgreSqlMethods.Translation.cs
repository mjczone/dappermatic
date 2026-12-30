using System.Text.RegularExpressions;
using MJCZone.DapperMatic.Models;
using MJCZone.DapperMatic.Providers.Base.Expressions;

namespace MJCZone.DapperMatic.Providers.PostgreSql;

public partial class PostgreSqlMethods
{
    /// <inheritdoc/>
    internal override SqlExpressionReader CreateExpressionReader(IReadOnlyList<DmColumn> columns) =>
        new PostgreSqlExpressionReader(columns);

    /// <inheritdoc/>
    internal override SqlExpressionWriter CreateExpressionWriter() => new PostgreSqlExpressionWriter(QuoteName);

    /// <inheritdoc/>
    internal override bool CanBeInKey(string columnType) => !TypesWithoutKey().IsMatch(columnType);

    [GeneratedRegex("^(json|xml|point|line|lseg|box|path|polygon|circle)$", RegexOptions.IgnoreCase)]
    private static partial Regex TypesWithoutKey();
}

using System.Text.RegularExpressions;
using MJCZone.DapperMatic.Models;
using MJCZone.DapperMatic.Providers.Base.Expressions;

namespace MJCZone.DapperMatic.Providers.MySql;

public partial class MySqlMethods
{
    /// <inheritdoc/>
    protected internal override bool HasIndexConditions => false;

    /// <inheritdoc/>
    protected internal override bool HasIncludedColumns => false;

    /// <inheritdoc/>
    internal override SqlExpressionReader CreateExpressionReader(IReadOnlyList<DmColumn> columns) =>
        new MySqlExpressionReader(columns);

    /// <inheritdoc/>
    internal override SqlExpressionWriter CreateExpressionWriter() => new MySqlExpressionWriter(QuoteName);

    /// <inheritdoc/>
    internal override bool CanBeInKey(string columnType) => !TypesWithoutKey().IsMatch(columnType);

    [GeneratedRegex("text|blob|json|geometry", RegexOptions.IgnoreCase)]
    private static partial Regex TypesWithoutKey();
}

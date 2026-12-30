using MJCZone.DapperMatic.Models;
using MJCZone.DapperMatic.Providers.Base.Expressions;

namespace MJCZone.DapperMatic.Providers.Sqlite;

public partial class SqliteMethods
{
    /// <inheritdoc/>
    protected internal override bool HasIncludedColumns => false;

    /// <inheritdoc/>
    internal override SqlExpressionReader CreateExpressionReader(IReadOnlyList<DmColumn> columns) =>
        new SqliteExpressionReader(columns);

    /// <inheritdoc/>
    internal override SqlExpressionWriter CreateExpressionWriter() => new SqliteExpressionWriter(QuoteName);

    /// <inheritdoc/>
    internal override string? DescribeOwnBehavior(string columnType) =>
        columnType.ToLowerInvariant() is SqliteTypes.sql_decimal or SqliteTypes.sql_numeric
            ? $"SQLite keeps as many digits as a number has in {columnType} without a precision"
            : null;
}

using System.Text.RegularExpressions;
using MJCZone.DapperMatic.Models;
using MJCZone.DapperMatic.Providers.Base.Expressions;

namespace MJCZone.DapperMatic.Providers.SqlServer;

public partial class SqlServerMethods
{
    /// <inheritdoc/>
    protected internal override bool HasIndexExpressions => false;

    /// <inheritdoc/>
    protected internal override bool HasTextWithoutUnicode => true;

    /// <inheritdoc/>
    protected internal override bool AllowsGeneratedInGenerated => false;

    /// <inheritdoc/>
    protected internal override bool HasOneNullInUnique => true;

    /// <inheritdoc/>
    protected internal override int? MaxNameLength => 128;

    /// <inheritdoc/>
    internal override SqlExpressionReader CreateExpressionReader(IReadOnlyList<DmColumn> columns) =>
        new SqlServerExpressionReader(columns);

    /// <inheritdoc/>
    internal override SqlExpressionWriter CreateExpressionWriter() => new SqlServerExpressionWriter(QuoteName);

    /// <inheritdoc/>
    internal override bool CanBeInKey(string columnType) => !TypesWithoutKey().IsMatch(columnType);

    /// <inheritdoc/>
    internal override string? DescribeOwnBehavior(string columnType) =>
        columnType.Equals(SqlServerTypes.sql_rowversion, StringComparison.OrdinalIgnoreCase)
        || columnType.Equals(SqlServerTypes.sql_timestamp, StringComparison.OrdinalIgnoreCase)
            ? "SQL Server gives the column another value with each change of a row"
            : null;

    /// <inheritdoc/>
    internal override DmForeignKeyAction GetSupportedAction(DmForeignKeyAction action) =>
        // SQL Server has no RESTRICT, and its NO ACTION refuses the same changes
        action == DmForeignKeyAction.Restrict
            ? DmForeignKeyAction.NoAction
            : action;

    [GeneratedRegex(@"\(max\)|^(n?text|image|xml)$", RegexOptions.IgnoreCase)]
    private static partial Regex TypesWithoutKey();
}

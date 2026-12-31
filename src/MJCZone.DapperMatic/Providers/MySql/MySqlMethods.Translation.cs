using System.Globalization;
using System.Text.RegularExpressions;
using MJCZone.DapperMatic.Models;
using MJCZone.DapperMatic.Providers.Base.Expressions;

namespace MJCZone.DapperMatic.Providers.MySql;

public partial class MySqlMethods
{
    private const int MaxKeyBytes = 3072;

    /// <inheritdoc/>
    protected internal override bool HasIndexConditions => false;

    /// <inheritdoc/>
    protected internal override bool HasIncludedColumns => false;

    /// <inheritdoc/>
    protected internal override int? MaxNameLength => 64;

    /// <inheritdoc/>
    /// <remarks>A character takes as many as 4 bytes, and all columns of a row together have at most 65,535.</remarks>
    protected internal override int? MaxTextLength => 16383;

    /// <inheritdoc/>
    internal override SqlExpressionReader CreateExpressionReader(IReadOnlyList<DmColumn> columns) =>
        new MySqlExpressionReader(columns);

    /// <inheritdoc/>
    internal override SqlExpressionWriter CreateExpressionWriter() => new MySqlExpressionWriter(QuoteName);

    /// <inheritdoc/>
    internal override bool CanBeInKey(string columnType) => !TypesWithoutKey().IsMatch(columnType);

    /// <inheritdoc/>
    internal override string? DescribeLongKey(IEnumerable<string> columnTypes) =>
        columnTypes
            .Select(t => LengthOfText().Match(t))
            .Where(m => m.Success)
            .Sum(m => long.Parse(m.Groups["length"].Value, CultureInfo.InvariantCulture) * (m.Groups["bytes"].Success ? 1 : 4))
        > MaxKeyBytes
            ? $"a key has at most {MaxKeyBytes} bytes in MySQL, and a character takes as many as 4"
            : null;

    /// <inheritdoc/>
    internal override string? DescribeOwnBehavior(string columnType) =>
        ListOfValues().IsMatch(columnType) ? $"MySQL accepts only the values in {columnType}" : null;

    [GeneratedRegex(@"^(?:var)?(?:char|(?<bytes>binary))\((?<length>\d+)\)", RegexOptions.IgnoreCase)]
    private static partial Regex LengthOfText();

    [GeneratedRegex(@"^(?:enum|set)\b", RegexOptions.IgnoreCase)]
    private static partial Regex ListOfValues();

    [GeneratedRegex("text|blob|json|geometry", RegexOptions.IgnoreCase)]
    private static partial Regex TypesWithoutKey();
}

using System.Diagnostics.CodeAnalysis;
using System.Text.RegularExpressions;

namespace MJCZone.DapperMatic.Models;

/// <summary>
/// Represents a column in an ordered list of columns. In an index, it can be an expression instead.
/// </summary>
[Serializable]
public partial class DmOrderedColumn
{
    /// <summary>
    /// Initializes a new instance of the <see cref="DmOrderedColumn"/> class.
    /// Used for deserialization.
    /// </summary>
    public DmOrderedColumn() { }

    /// <summary>
    /// Initializes a new instance of the <see cref="DmOrderedColumn"/> class.
    /// </summary>
    /// <param name="columnName">Name of the column.</param>
    /// <param name="order">Order of the column.</param>
    [SetsRequiredMembers]
    public DmOrderedColumn(string columnName, DmColumnOrder order = DmColumnOrder.Ascending)
    {
        ColumnName = columnName;
        Order = order;
    }

    /// <summary>
    /// Gets or sets the name of the column. Empty for an expression.
    /// </summary>
    public required string ColumnName { get; set; }

    /// <summary>
    /// Gets or sets the order of the column.
    /// </summary>
    public required DmColumnOrder Order { get; set; }

    /// <summary>
    /// Gets or sets the SQL expression that an index has as a key instead of a column, such as <c>lower(email)</c>.
    /// Null for a column.
    /// </summary>
    /// <remarks>
    /// <para>Only for indexes. A constraint cannot have an expression as a key.</para>
    /// <para>
    /// PostgreSQL, SQLite and MySQL 8.0.13 and later support this. SQL Server, MariaDB and earlier versions of MySQL do
    /// not: there, DapperMatic does not create the index, because no other index does the same.
    /// </para>
    /// </remarks>
    public string? Expression { get; set; }

    /// <summary>
    /// Gets the part of a generated index name that stands for this key.
    /// </summary>
    internal string NamePart => Expression is null ? ColumnName : NotInNames().Replace(Expression, "_").Trim('_');

    /// <summary>
    /// Creates a key of an index that is an expression instead of a column.
    /// </summary>
    /// <param name="expression">
    /// The SQL expression, such as <c>lower(email)</c>. PostgreSQL, SQLite and MySQL 8.0.13 and later support this. On SQL
    /// Server, MariaDB and earlier versions of MySQL, DapperMatic does not create the index.
    /// </param>
    /// <param name="order">The order of the key.</param>
    /// <returns>The key.</returns>
    public static DmOrderedColumn FromExpression(string expression, DmColumnOrder order = DmColumnOrder.Ascending)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(expression);
        var text = SqlExpressionText.StripParentheses(expression);

        // Databases store a name in parentheses as a column too
        return ColumnNameOnly().Match(text) is { Success: true } name
            ? new DmOrderedColumn(name.Groups["name"].Value, order)
            : new DmOrderedColumn(string.Empty, order) { Expression = text };
    }

    /// <summary>
    /// Returns a string that represents the current object.
    /// </summary>
    /// <returns>A string that represents the current object.</returns>
    public override string ToString() => ToString(true);

    /// <summary>
    /// Returns a string that represents the current object.
    /// </summary>
    /// <param name="includeOrder">if set to <c>true</c> includes the order in the string.</param>
    /// <returns>A string that represents the current object.</returns>
    public string ToString(bool includeOrder) =>
        $"{(Expression is null ? ColumnName : $"({Expression})")}{(includeOrder ? Order == DmColumnOrder.Descending ? " DESC" : string.Empty : string.Empty)}";

    /// <summary>
    /// Parses a string representation of an ordered column.
    /// </summary>
    /// <param name="input">The string representation of the ordered column (e.g., "ColumnName DESC").</param>
    /// <returns>A <see cref="DmOrderedColumn"/> instance.</returns>
    public static DmOrderedColumn Parse(string input)
    {
        if (string.IsNullOrWhiteSpace(input))
        {
            throw new ArgumentException("Input cannot be null or whitespace.", nameof(input));
        }

        var order = DmColumnOrder.Ascending;

        var parts = input.Trim().Split(' ', StringSplitOptions.RemoveEmptyEntries);
        var lastPart = parts[^1].ToUpperInvariant();

        // Split on last space to separate column name and order
        string? columnName;
        if (
            parts.Length > 1
            && (
                lastPart.Equals("ASC", StringComparison.OrdinalIgnoreCase)
                || lastPart.Equals("DESC", StringComparison.OrdinalIgnoreCase)
            )
        )
        {
            columnName = input.Trim()[..^lastPart.Length].TrimEnd();
            order = lastPart == "DESC" ? DmColumnOrder.Descending : DmColumnOrder.Ascending;
        }
        else
        {
            columnName = input.Trim();
        }
        return new DmOrderedColumn(columnName, order);
    }

    /// <summary>
    /// Determines whether the name of a key has characters that make it an expression, unless the table has such a column.
    /// </summary>
    /// <param name="key">The key.</param>
    /// <returns><c>true</c> if it does; otherwise, <c>false</c>.</returns>
    internal static bool CanBeExpression(DmOrderedColumn key) =>
        key.Expression is null && NotInColumnNames().IsMatch(key.ColumnName);

    /// <summary>
    /// Turns each name that can only be an expression into one, such as <c>(lower(email))</c> or <c>lower(email)</c>.
    /// </summary>
    /// <param name="keys">The keys of an index, as they were written.</param>
    /// <param name="columnNames">The columns of the table. A name in this list is always a column.</param>
    /// <returns>The keys.</returns>
    internal static List<DmOrderedColumn> ToIndexKeys(
        IEnumerable<DmOrderedColumn> keys,
        IEnumerable<string>? columnNames = null
    )
    {
        var columns = columnNames?.ToHashSet(StringComparer.OrdinalIgnoreCase) ?? [];
        return
        [
            .. keys.Select(k =>
                CanBeExpression(k) && !columns.Contains(k.ColumnName)
                    ? FromExpression(k.ColumnName, k.Order)
                    : k
            ),
        ];
    }

    [GeneratedRegex(@"[()<>=+*/|!%:,']")]
    private static partial Regex NotInColumnNames();

    [GeneratedRegex("""^(?:(?<name>[^\W\d]\w*)|"(?<name>[^"]+)"|`(?<name>[^`]+)`|\[(?<name>[^\]]+)\])$""")]
    private static partial Regex ColumnNameOnly();

    [GeneratedRegex(@"\W+")]
    private static partial Regex NotInNames();
}

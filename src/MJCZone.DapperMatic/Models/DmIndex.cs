using System.Diagnostics.CodeAnalysis;

namespace MJCZone.DapperMatic.Models;

/// <summary>
/// Represents an index on a table.
/// </summary>
[Serializable]
public class DmIndex
{
    /// <summary>
    /// Initializes a new instance of the <see cref="DmIndex"/> class.
    /// Used for deserialization.
    /// </summary>
    public DmIndex() { }

    /// <summary>
    /// Initializes a new instance of the <see cref="DmIndex"/> class.
    /// Used when schema name and table name are not necessary as when creating a table.
    /// </summary>
    /// <param name="indexName">The index name.</param>
    /// <param name="columns">The columns in the index.</param>
    /// <param name="isUnique">Indicates whether the index is unique.</param>
    [SetsRequiredMembers]
    public DmIndex(string indexName, DmOrderedColumn[] columns, bool isUnique = false)
        : this(null, string.Empty, indexName, columns, isUnique) { }

    /// <summary>
    /// Initializes a new instance of the <see cref="DmIndex"/> class.
    /// </summary>
    /// <param name="schemaName">The schema name.</param>
    /// <param name="tableName">The table name.</param>
    /// <param name="indexName">The index name.</param>
    /// <param name="columns">The columns in the index.</param>
    /// <param name="isUnique">Indicates whether the index is unique.</param>
    [SetsRequiredMembers]
    public DmIndex(
        string? schemaName,
        string tableName,
        string indexName,
        DmOrderedColumn[] columns,
        bool isUnique = false
    )
    {
        SchemaName = schemaName;
        TableName = tableName;
        IndexName = indexName;
        Columns = [.. columns];
        IsUnique = isUnique;
    }

    /// <summary>
    /// Gets or sets the schema name.
    /// </summary>
    public string? SchemaName { get; set; }

    /// <summary>
    /// Gets or sets the table name.
    /// </summary>
    public required string TableName { get; set; }

    /// <summary>
    /// Gets or sets the index name.
    /// </summary>
    public required string IndexName { get; set; }

    /// <summary>
    /// Gets or sets the keys: columns, or expressions such as <c>lower(email)</c>. See
    /// <see cref="DmOrderedColumn.FromExpression"/>.
    /// </summary>
    public required List<DmOrderedColumn> Columns { get; set; } = [];

    /// <summary>
    /// Gets or sets a value indicating whether the index is unique.
    /// </summary>
    public bool IsUnique { get; set; }

    /// <summary>
    /// Gets or sets the columns that the index stores besides its keys, so that a query for them does not have to read the
    /// table.
    /// </summary>
    /// <remarks>
    /// PostgreSQL and SQL Server support this. MySQL, MariaDB and SQLite do not: there, DapperMatic creates the index
    /// without these columns. It finds the same rows.
    /// </remarks>
    public List<string> IncludedColumns { get; set; } = [];

    /// <summary>
    /// Gets or sets the condition that a row must meet to be in the index, such as <c>deleted_at IS NULL</c>. Null for an
    /// index of all rows.
    /// </summary>
    /// <remarks>
    /// <para>PostgreSQL, SQL Server and SQLite support this. MySQL and MariaDB do not. There:</para>
    /// <list type="bullet">
    /// <item><description>
    /// DapperMatic creates an index that is not unique without the condition. It finds the same rows.
    /// </description></item>
    /// <item><description>
    /// DapperMatic does not create a unique index. Without the condition, it would refuse valid rows.
    /// </description></item>
    /// </list>
    /// </remarks>
    public string? Condition { get; set; }

    /// <summary>
    /// Gets or sets the names this index has had before, most recent first.
    /// </summary>
    /// <remarks>
    /// Reconciliation renames an existing index found under one of these names instead of creating a new one.
    /// The names cost nothing to keep: they are only consulted when the current name is missing.
    /// </remarks>
    public List<string> PreviousNames { get; set; } = [];

    /// <summary>
    /// Gets or sets what the stored index has that a model cannot describe, such as <c>gin</c>. Null for an ordinary index.
    /// </summary>
    internal string? OtherFeatures { get; set; }

    /// <summary>
    /// Gets a value indicating whether the index has a condition or an expression.
    /// </summary>
    internal bool HasExpressions => Condition is not null || Columns.Exists(c => c.Expression is not null);

    /// <inheritdoc/>
    public override string ToString() =>
        $"{(IsUnique ? "unique " : string.Empty)}({string.Join(", ", Columns)})"
        + (IncludedColumns.Count > 0 ? $" include ({string.Join(", ", IncludedColumns)})" : string.Empty)
        + (Condition is null ? string.Empty : $" where {Condition}")
        + (OtherFeatures is null ? string.Empty : $" [{OtherFeatures}]");

    /// <summary>
    /// Determines whether the index uses a column: as a key, as an included column, in an expression or in its condition.
    /// </summary>
    /// <param name="columnName">The name of the column.</param>
    /// <returns><c>true</c> if it does; otherwise, <c>false</c>.</returns>
    internal bool Uses(string columnName) =>
        Columns.Exists(c =>
            c.ColumnName.Equals(columnName, StringComparison.OrdinalIgnoreCase)
            || SqlExpressionText.Mentions(c.Expression, columnName)
        )
        || IncludedColumns.Contains(columnName, StringComparer.OrdinalIgnoreCase)
        || UsesInCondition(columnName);

    /// <summary>
    /// Determines whether the condition of the index uses a column.
    /// </summary>
    /// <param name="columnName">The name of the column.</param>
    /// <returns><c>true</c> if it does; otherwise, <c>false</c>.</returns>
    internal bool UsesInCondition(string columnName) => SqlExpressionText.Mentions(Condition, columnName);

    /// <summary>
    /// Returns a copy with other keys, included columns and condition.
    /// </summary>
    /// <param name="columns">The keys.</param>
    /// <param name="includedColumns">The included columns.</param>
    /// <param name="condition">The condition, or null.</param>
    /// <returns>The copy.</returns>
    internal DmIndex With(
        IEnumerable<DmOrderedColumn> columns,
        IEnumerable<string> includedColumns,
        string? condition
    ) =>
        new(SchemaName, TableName, IndexName, [.. columns], IsUnique)
        {
            IncludedColumns = [.. includedColumns],
            Condition = condition,
            PreviousNames = PreviousNames,
        };
}

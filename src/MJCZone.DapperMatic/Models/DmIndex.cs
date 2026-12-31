using System.Diagnostics.CodeAnalysis;
using System.Globalization;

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
    /// Gets the database that the index is for, or null when it is for every database.
    /// </summary>
    /// <remarks>
    /// On its database, such an index takes the place of an index for every database that has the same name. The other
    /// databases ignore it.
    /// </remarks>
    public virtual DbProviderType? ProviderType => null;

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

    /// <summary>
    /// Gets a value indicating whether the index has text that a database can write in another way than the model.
    /// </summary>
    internal bool HasRewrittenText => HasExpressions || GetFeatures().Any();

    /// <inheritdoc/>
    public override string ToString() =>
        $"{(IsUnique ? "unique " : string.Empty)}({string.Join(", ", Columns)})"
        + (IncludedColumns.Count > 0 ? $" include ({string.Join(", ", IncludedColumns)})" : string.Empty)
        + (Condition is null ? string.Empty : $" where {Condition}")
        + (DescribeFeatures() is { } features ? $" [{features}]" : string.Empty)
        + (OtherFeatures is null ? string.Empty : $" [{OtherFeatures}]");

    /// <summary>
    /// Gets what the index has that only its database supports, by name.
    /// </summary>
    /// <returns>The features that are set. Two indexes that differ in them have different values here.</returns>
    /// <remarks>The migrator notices that a feature changed only when it is here.</remarks>
    public virtual IEnumerable<KeyValuePair<string, string>> GetFeatures() => [];

    /// <summary>
    /// Gets the index as one for every database, without what only its database supports.
    /// </summary>
    /// <returns>The index.</returns>
    internal DmIndex ToShared() =>
        new(SchemaName, TableName, IndexName, [.. Columns], IsUnique)
        {
            IncludedColumns = IncludedColumns,
            Condition = Condition,
            OtherFeatures = OtherFeatures,
        };

    /// <summary>
    /// Describes what the index has that only its database supports.
    /// </summary>
    /// <returns>The description, or null when it has nothing of the kind.</returns>
    internal string? DescribeFeatures()
    {
        var features = GetFeatures().Select(f => $"{f.Key}: {f.Value}").ToList();
        return features.Count == 0 ? null : string.Join("; ", features);
    }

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
    /// Copies the index, so that the copy can get another schema or table name.
    /// </summary>
    /// <returns>The copy.</returns>
    internal DmIndex Copy() => (DmIndex)MemberwiseClone();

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
    )
    {
        var copy = (DmIndex)MemberwiseClone();
        copy.Columns = [.. columns];
        copy.IncludedColumns = [.. includedColumns];
        copy.Condition = condition;
        copy.OtherFeatures = null;
        return copy;
    }

    /// <summary>
    /// Describes a feature that each key has for itself.
    /// </summary>
    /// <param name="values">The value for each key, in the order of the keys. Null or an empty text means the default.</param>
    /// <returns>The description, or null when every key has the default.</returns>
    protected static string? DescribeForKeys(IEnumerable<string?> values)
    {
        var set = values
            .Select((value, i) => (Value: value?.Trim(), Key: i + 1))
            .Where(v => !string.IsNullOrEmpty(v.Value))
            .Select(v => string.Create(CultureInfo.InvariantCulture, $"{v.Value} on key {v.Key}"))
            .ToList();
        return set.Count == 0 ? null : string.Join(", ", set);
    }

    /// <summary>
    /// Describes options that are written as <c>name=value</c>. Their order does not matter, nor the case of the names.
    /// </summary>
    /// <param name="options">The options.</param>
    /// <returns>The description, or null when there are none.</returns>
    protected static string? DescribeOptions(IEnumerable<string> options)
    {
        var set = options
            .Select(option => option.Split('=', 2, StringSplitOptions.TrimEntries))
            .Select(parts => string.Join("=", parts.Skip(1).Prepend(parts[0].ToLowerInvariant())))
            .Order(StringComparer.Ordinal)
            .ToList();
        return set.Count == 0 ? null : string.Join(", ", set);
    }
}

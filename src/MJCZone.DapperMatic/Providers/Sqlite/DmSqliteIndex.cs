using System.Diagnostics.CodeAnalysis;

namespace MJCZone.DapperMatic.Models;

/// <summary>
/// An index with what only SQLite supports. The other databases ignore it.
/// </summary>
/// <remarks>
/// Reading a table from SQLite gives a <see cref="DmSqliteIndex"/> for each index that uses one of these features, and a
/// <see cref="DmIndex"/> for each other index.
/// </remarks>
[Serializable]
public class DmSqliteIndex : DmIndex
{
    /// <summary>
    /// Initializes a new instance of the <see cref="DmSqliteIndex"/> class.
    /// Used for deserialization.
    /// </summary>
    public DmSqliteIndex() { }

    /// <summary>
    /// Initializes a new instance of the <see cref="DmSqliteIndex"/> class.
    /// Used when schema name and table name are not necessary as when creating a table.
    /// </summary>
    /// <param name="indexName">The index name.</param>
    /// <param name="columns">The columns in the index.</param>
    /// <param name="isUnique">Indicates whether the index is unique.</param>
    [SetsRequiredMembers]
    public DmSqliteIndex(
        string indexName,
        DmOrderedColumn[] columns,
        bool isUnique = false
    )
        : this(null, string.Empty, indexName, columns, isUnique) { }

    /// <summary>
    /// Initializes a new instance of the <see cref="DmSqliteIndex"/> class.
    /// </summary>
    /// <param name="schemaName">The schema name.</param>
    /// <param name="tableName">The table name.</param>
    /// <param name="indexName">The index name.</param>
    /// <param name="columns">The columns in the index.</param>
    /// <param name="isUnique">Indicates whether the index is unique.</param>
    [SetsRequiredMembers]
    public DmSqliteIndex(
        string? schemaName,
        string tableName,
        string indexName,
        DmOrderedColumn[] columns,
        bool isUnique = false
    )
        : base(schemaName, tableName, indexName, columns, isUnique) { }

    /// <inheritdoc/>
    public override DbProviderType? ProviderType => DbProviderType.Sqlite;

    /// <summary>
    /// Gets or sets the collation of each key, in the order of the keys, such as <c>NOCASE</c>. Null, or no entry, means the collation of
    /// the column.
    /// </summary>
    public List<string?> Collations { get; set; } = [];

    /// <inheritdoc/>
    public override IEnumerable<KeyValuePair<string, string>> GetFeatures()
    {
        if (DescribeForKeys(Collations.Select(c => c?.ToUpperInvariant())) is { } collations)
        {
            yield return new("collation", collations);
        }
    }
}

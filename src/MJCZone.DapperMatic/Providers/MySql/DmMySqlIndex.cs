using System.Diagnostics.CodeAnalysis;
using System.Globalization;

namespace MJCZone.DapperMatic.Models;

/// <summary>
/// An index with what only MySQL and MariaDB supports. The other databases ignore it.
/// </summary>
/// <remarks>
/// Reading a table from MySQL and MariaDB gives a <see cref="DmMySqlIndex"/> for each index that uses one of these features, and a
/// <see cref="DmIndex"/> for each other index.
/// </remarks>
[Serializable]
public class DmMySqlIndex : DmIndex
{
    /// <summary>
    /// Initializes a new instance of the <see cref="DmMySqlIndex"/> class.
    /// Used for deserialization.
    /// </summary>
    public DmMySqlIndex() { }

    /// <summary>
    /// Initializes a new instance of the <see cref="DmMySqlIndex"/> class.
    /// Used when schema name and table name are not necessary as when creating a table.
    /// </summary>
    /// <param name="indexName">The index name.</param>
    /// <param name="columns">The columns in the index.</param>
    /// <param name="isUnique">Indicates whether the index is unique.</param>
    /// <param name="indexType">The kind of the index. See <see cref="IndexType"/>.</param>
    [SetsRequiredMembers]
    public DmMySqlIndex(
        string indexName,
        DmOrderedColumn[] columns,
        bool isUnique = false,
        DmMySqlIndexType indexType = DmMySqlIndexType.Default
    )
        : this(null, string.Empty, indexName, columns, isUnique, indexType) { }

    /// <summary>
    /// Initializes a new instance of the <see cref="DmMySqlIndex"/> class.
    /// </summary>
    /// <param name="schemaName">The schema name.</param>
    /// <param name="tableName">The table name.</param>
    /// <param name="indexName">The index name.</param>
    /// <param name="columns">The columns in the index.</param>
    /// <param name="isUnique">Indicates whether the index is unique.</param>
    /// <param name="indexType">The kind of the index. See <see cref="IndexType"/>.</param>
    [SetsRequiredMembers]
    public DmMySqlIndex(
        string? schemaName,
        string tableName,
        string indexName,
        DmOrderedColumn[] columns,
        bool isUnique = false,
        DmMySqlIndexType indexType = DmMySqlIndexType.Default
    )
        : base(schemaName, tableName, indexName, columns, isUnique)
    {
        IndexType = indexType;
    }

    /// <inheritdoc/>
    public override DbProviderType? ProviderType => DbProviderType.MySql;

    /// <summary>
    /// Gets or sets the kind of the index.
    /// </summary>
    public DmMySqlIndexType IndexType { get; set; }

    /// <summary>
    /// Gets or sets how much of each key is in the index, in the order of the keys: characters of text, or bytes of binary data. 0,
    /// or no entry, means all of it. A <c>text</c> or <c>blob</c> column needs a length.
    /// </summary>
    public List<int> PrefixLengths { get; set; } = [];

    /// <summary>
    /// Gets or sets a value indicating whether queries ignore the index. The database still keeps it up to date, so this shows
    /// whether you can drop it.
    /// </summary>
    /// <remarks>
    /// MySQL 8.0 and MariaDB 10.6 support this. On earlier versions, DapperMatic creates the index as an ordinary one.
    /// </remarks>
    public bool IsInvisible { get; set; }

    /// <summary>
    /// Gets or sets the parser that splits text into words for a full-text index, such as <c>ngram</c> for Chinese, Japanese and
    /// Korean.
    /// </summary>
    public string? Parser { get; set; }

    /// <summary>
    /// Gets or sets the options of a vector index, such as <c>m=8</c> and <c>distance=cosine</c>.
    /// </summary>
    public List<string> Options { get; set; } = [];

    /// <inheritdoc/>
    public override IEnumerable<KeyValuePair<string, string>> GetFeatures()
    {
        if (IndexType != DmMySqlIndexType.Default)
        {
            yield return new("type", IndexType.ToString());
        }

        if (
            DescribeForKeys(PrefixLengths.Select(l => l == 0 ? null : l.ToString(CultureInfo.InvariantCulture))) is
            { } prefixLengths
        )
        {
            yield return new("prefix length", prefixLengths);
        }

        if (IsInvisible)
        {
            yield return new("invisible", "yes");
        }

        if (!string.IsNullOrWhiteSpace(Parser))
        {
            yield return new("parser", Parser.Trim().ToLowerInvariant());
        }

        if (DescribeOptions(Options) is { } options)
        {
            yield return new("options", options);
        }
    }
}

using MJCZone.DapperMatic.Models;

namespace MJCZone.DapperMatic.DataAnnotations;

/// <summary>
/// Declares an index with what only MySQL and MariaDB supports. The other databases ignore it.
/// </summary>
/// <remarks>
/// On MySQL and MariaDB, it takes the place of a <see cref="DmIndexAttribute"/> with the same name. So a model can have an ordinary index
/// for every database, and another one for MySQL and MariaDB.
/// </remarks>
/// <example>
/// <code>
/// [DmMySqlIndex(columnNames: ["title", "body"], indexName: "ix_articles_text", IndexType = DmMySqlIndexType.FullText)]
/// public class Article { }
/// </code>
/// </example>
[AttributeUsage(AttributeTargets.Property | AttributeTargets.Class, AllowMultiple = true, Inherited = false)]
public sealed class DmMySqlIndexAttribute : DmIndexAttribute
{
    /// <summary>
    /// Initializes a new instance of the <see cref="DmMySqlIndexAttribute"/> class.
    /// </summary>
    /// <param name="isUnique">A value indicating whether the index is unique.</param>
    /// <param name="columnNames">
    /// The keys of the index: names of columns, or SQL expressions such as <c>(lower(email))</c>. Required when applied to a
    /// class. Not used when applied to a property.
    /// </param>
    /// <param name="indexName">The name of the index.</param>
    public DmMySqlIndexAttribute(bool isUnique = false, string[]? columnNames = null, string? indexName = null)
        : base(isUnique, columnNames, indexName) { }

    /// <summary>
    /// Gets or sets the kind of the index.
    /// </summary>
    public DmMySqlIndexType IndexType { get; set; }

    /// <summary>
    /// Gets or sets how much of each key is in the index, in the order of the keys: characters of text, or bytes of binary data. 0,
    /// or no entry, means all of it. A <c>text</c> or <c>blob</c> column needs a length.
    /// </summary>
    public int[]? PrefixLengths { get; set; }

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
    public string[]? Options { get; set; }

    /// <inheritdoc/>
    protected override DmIndex CreateIndex(
        string? schemaName,
        string tableName,
        string indexName,
        DmOrderedColumn[] keys
    ) =>
        new DmMySqlIndex(schemaName, tableName, indexName, keys, IsUnique, IndexType)
        {
            PrefixLengths = [.. PrefixLengths ?? []],
            IsInvisible = IsInvisible,
            Parser = Parser,
            Options = [.. Options ?? []],
        };
}

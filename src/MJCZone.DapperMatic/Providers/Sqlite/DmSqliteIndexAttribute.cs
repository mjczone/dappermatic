using MJCZone.DapperMatic.Models;

namespace MJCZone.DapperMatic.DataAnnotations;

/// <summary>
/// Declares an index with what only SQLite supports. The other databases ignore it.
/// </summary>
/// <remarks>
/// On SQLite, it takes the place of a <see cref="DmIndexAttribute"/> with the same name. So a model can have an ordinary index
/// for every database, and another one for SQLite.
/// </remarks>
/// <example>
/// <code>
/// [DmSqliteIndex(columnNames: ["title"], indexName: "ix_articles_title", Collations = ["NOCASE"])]
/// public class Article { }
/// </code>
/// </example>
[AttributeUsage(AttributeTargets.Property | AttributeTargets.Class, AllowMultiple = true, Inherited = false)]
public sealed class DmSqliteIndexAttribute : DmIndexAttribute
{
    /// <summary>
    /// Initializes a new instance of the <see cref="DmSqliteIndexAttribute"/> class.
    /// </summary>
    /// <param name="isUnique">A value indicating whether the index is unique.</param>
    /// <param name="columnNames">
    /// The keys of the index: names of columns, or SQL expressions such as <c>(lower(email))</c>. Required when applied to a
    /// class. Not used when applied to a property.
    /// </param>
    /// <param name="indexName">The name of the index.</param>
    public DmSqliteIndexAttribute(bool isUnique = false, string[]? columnNames = null, string? indexName = null)
        : base(isUnique, columnNames, indexName) { }

    /// <summary>
    /// Gets or sets the collation of each key, in the order of the keys, such as <c>NOCASE</c>. An empty text means the collation of
    /// the column.
    /// </summary>
    public string[]? Collations { get; set; }

    /// <inheritdoc/>
    protected override DmIndex CreateIndex(
        string? schemaName,
        string tableName,
        string indexName,
        DmOrderedColumn[] keys
    ) =>
        new DmSqliteIndex(schemaName, tableName, indexName, keys, IsUnique) { Collations = [.. Collations ?? []] };
}

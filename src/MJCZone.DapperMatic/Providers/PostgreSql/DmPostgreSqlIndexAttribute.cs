using MJCZone.DapperMatic.Models;

namespace MJCZone.DapperMatic.DataAnnotations;

/// <summary>
/// Declares an index with what only PostgreSQL supports. The other databases ignore it.
/// </summary>
/// <remarks>
/// On PostgreSQL, it takes the place of a <see cref="DmIndexAttribute"/> with the same name. So a model can have an ordinary
/// index for every database, and another one for PostgreSQL.
/// </remarks>
/// <example>
/// <code>
/// [DmPostgreSqlIndex(columnNames: ["data"], indexName: "ix_docs_data", Method = "gin", OperatorClasses = ["jsonb_path_ops"])]
/// public class Doc { }
/// </code>
/// </example>
[AttributeUsage(AttributeTargets.Property | AttributeTargets.Class, AllowMultiple = true, Inherited = false)]
public sealed class DmPostgreSqlIndexAttribute : DmIndexAttribute
{
    /// <summary>
    /// Initializes a new instance of the <see cref="DmPostgreSqlIndexAttribute"/> class.
    /// </summary>
    /// <param name="isUnique">A value indicating whether the index is unique.</param>
    /// <param name="columnNames">
    /// The keys of the index: names of columns, or SQL expressions such as <c>(lower(email))</c>. Required when applied to a
    /// class. Not used when applied to a property.
    /// </param>
    /// <param name="indexName">The name of the index.</param>
    public DmPostgreSqlIndexAttribute(bool isUnique = false, string[]? columnNames = null, string? indexName = null)
        : base(isUnique, columnNames, indexName) { }

    /// <summary>
    /// Gets or sets the method of the index: <c>btree</c>, <c>hash</c>, <c>gin</c>, <c>gist</c>, <c>spgist</c>, <c>brin</c>, or
    /// one that an extension adds, such as <c>hnsw</c>. When it is not set, PostgreSQL uses <c>btree</c>.
    /// </summary>
    public string? Method { get; set; }

    /// <summary>
    /// Gets or sets the operator class of each key, in the order of the keys, such as <c>jsonb_path_ops</c>. Use an empty text
    /// for the default one.
    /// </summary>
    public string[]? OperatorClasses { get; set; }

    /// <summary>
    /// Gets or sets the collation of each key, in the order of the keys, such as <c>C</c>. Use an empty text for the collation
    /// of the column.
    /// </summary>
    public string[]? Collations { get; set; }

    /// <summary>
    /// Gets or sets where the nulls of each key are, in the order of the keys.
    /// </summary>
    public DmPostgreSqlNullsOrder[]? NullsOrders { get; set; }

    /// <summary>
    /// Gets or sets a value indicating whether a unique index accepts only one row with a null.
    /// </summary>
    /// <remarks>
    /// PostgreSQL 15 and later support this. On earlier versions, DapperMatic does not create the index, because it would accept
    /// rows that the model refuses.
    /// </remarks>
    public bool NullsNotDistinct { get; set; }

    /// <summary>
    /// Gets or sets the options of the index, such as <c>fillfactor=70</c>, or <c>m=16</c> for an <c>hnsw</c> index.
    /// </summary>
    public string[]? Options { get; set; }

    /// <inheritdoc/>
    protected override DmIndex CreateIndex(
        string? schemaName,
        string tableName,
        string indexName,
        DmOrderedColumn[] keys
    ) =>
        new DmPostgreSqlIndex(schemaName, tableName, indexName, keys, IsUnique, Method)
        {
            OperatorClasses = [.. OperatorClasses ?? []],
            Collations = [.. Collations ?? []],
            NullsOrders = [.. NullsOrders ?? []],
            NullsNotDistinct = NullsNotDistinct,
            Options = [.. Options ?? []],
        };
}

using System.Diagnostics.CodeAnalysis;

namespace MJCZone.DapperMatic.Models;

/// <summary>
/// An index with what only PostgreSQL supports. The other databases ignore it.
/// </summary>
/// <remarks>
/// Reading a table from PostgreSQL gives a <see cref="DmPostgreSqlIndex"/> for each index that uses one of these features, and
/// a <see cref="DmIndex"/> for each other index.
/// </remarks>
[Serializable]
public class DmPostgreSqlIndex : DmIndex
{
    /// <summary>
    /// Initializes a new instance of the <see cref="DmPostgreSqlIndex"/> class.
    /// Used for deserialization.
    /// </summary>
    public DmPostgreSqlIndex() { }

    /// <summary>
    /// Initializes a new instance of the <see cref="DmPostgreSqlIndex"/> class.
    /// Used when schema name and table name are not necessary as when creating a table.
    /// </summary>
    /// <param name="indexName">The index name.</param>
    /// <param name="columns">The columns in the index.</param>
    /// <param name="isUnique">Indicates whether the index is unique.</param>
    /// <param name="method">The method, such as <c>gin</c>. See <see cref="Method"/>.</param>
    [SetsRequiredMembers]
    public DmPostgreSqlIndex(string indexName, DmOrderedColumn[] columns, bool isUnique = false, string? method = null)
        : this(null, string.Empty, indexName, columns, isUnique, method) { }

    /// <summary>
    /// Initializes a new instance of the <see cref="DmPostgreSqlIndex"/> class.
    /// </summary>
    /// <param name="schemaName">The schema name.</param>
    /// <param name="tableName">The table name.</param>
    /// <param name="indexName">The index name.</param>
    /// <param name="columns">The columns in the index.</param>
    /// <param name="isUnique">Indicates whether the index is unique.</param>
    /// <param name="method">The method, such as <c>gin</c>. See <see cref="Method"/>.</param>
    [SetsRequiredMembers]
    public DmPostgreSqlIndex(
        string? schemaName,
        string tableName,
        string indexName,
        DmOrderedColumn[] columns,
        bool isUnique = false,
        string? method = null
    )
        : base(schemaName, tableName, indexName, columns, isUnique)
    {
        Method = method;
    }

    /// <inheritdoc/>
    public override DbProviderType? ProviderType => DbProviderType.PostgreSql;

    /// <summary>
    /// Gets or sets the method of the index: <c>btree</c>, <c>hash</c>, <c>gin</c>, <c>gist</c>, <c>spgist</c>, <c>brin</c>, or
    /// one that an extension adds, such as <c>hnsw</c>. Null means <c>btree</c>.
    /// </summary>
    public string? Method { get; set; }

    /// <summary>
    /// Gets or sets the operator class of each key, in the order of the keys, such as <c>jsonb_path_ops</c>. Null, or no entry,
    /// means the default one for the type of the key.
    /// </summary>
    /// <remarks>An operator class can have parameters: <c>gist_trgm_ops(siglen=32)</c>.</remarks>
    public List<string?> OperatorClasses { get; set; } = [];

    /// <summary>
    /// Gets or sets the collation of each key, in the order of the keys, such as <c>C</c>. Null, or no entry, means the
    /// collation of the column.
    /// </summary>
    public List<string?> Collations { get; set; } = [];

    /// <summary>
    /// Gets or sets where the nulls of each key are, in the order of the keys. No entry means
    /// <see cref="DmPostgreSqlNullsOrder.Default"/>.
    /// </summary>
    public List<DmPostgreSqlNullsOrder> NullsOrders { get; set; } = [];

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
    public List<string> Options { get; set; } = [];

    /// <inheritdoc/>
    public override IEnumerable<KeyValuePair<string, string>> GetFeatures()
    {
        if (!string.IsNullOrWhiteSpace(Method) && !Method.Trim().Equals("btree", StringComparison.OrdinalIgnoreCase))
        {
            yield return new("method", Method.Trim().ToLowerInvariant());
        }

        if (DescribeForKeys(OperatorClasses) is { } operatorClasses)
        {
            yield return new("operator class", operatorClasses);
        }

        if (DescribeForKeys(Collations) is { } collations)
        {
            yield return new("collation", collations);
        }

        if (
            DescribeForKeys(NullsOrders.Select(n => n == DmPostgreSqlNullsOrder.Default ? null : n.ToString().ToLowerInvariant())) is
            { } nulls
        )
        {
            yield return new("nulls", nulls);
        }

        if (NullsNotDistinct)
        {
            yield return new("nulls not distinct", "yes");
        }

        if (DescribeOptions(Options) is { } options)
        {
            yield return new("options", options);
        }
    }
}

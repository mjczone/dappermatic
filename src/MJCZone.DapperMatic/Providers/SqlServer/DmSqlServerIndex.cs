using System.Diagnostics.CodeAnalysis;
using System.Globalization;

namespace MJCZone.DapperMatic.Models;

/// <summary>
/// An index with what only SQL Server supports. The other databases ignore it.
/// </summary>
/// <remarks>
/// Reading a table from SQL Server gives a <see cref="DmSqlServerIndex"/> for each index that uses one of these features, and a
/// <see cref="DmIndex"/> for each other index.
/// </remarks>
[Serializable]
public class DmSqlServerIndex : DmIndex
{
    /// <summary>
    /// Initializes a new instance of the <see cref="DmSqlServerIndex"/> class.
    /// Used for deserialization.
    /// </summary>
    public DmSqlServerIndex() { }

    /// <summary>
    /// Initializes a new instance of the <see cref="DmSqlServerIndex"/> class.
    /// Used when schema name and table name are not necessary as when creating a table.
    /// </summary>
    /// <param name="indexName">The index name.</param>
    /// <param name="columns">The columns in the index.</param>
    /// <param name="isUnique">Indicates whether the index is unique.</param>
    /// <param name="isClustered">Indicates whether the index is clustered. See <see cref="IsClustered"/>.</param>
    /// <param name="isColumnstore">Indicates whether it is a columnstore index. See <see cref="IsColumnstore"/>.</param>
    [SetsRequiredMembers]
    public DmSqlServerIndex(
        string indexName,
        DmOrderedColumn[] columns,
        bool isUnique = false,
        bool isClustered = false,
        bool isColumnstore = false
    )
        : this(null, string.Empty, indexName, columns, isUnique, isClustered, isColumnstore) { }

    /// <summary>
    /// Initializes a new instance of the <see cref="DmSqlServerIndex"/> class.
    /// </summary>
    /// <param name="schemaName">The schema name.</param>
    /// <param name="tableName">The table name.</param>
    /// <param name="indexName">The index name.</param>
    /// <param name="columns">The columns in the index.</param>
    /// <param name="isUnique">Indicates whether the index is unique.</param>
    /// <param name="isClustered">Indicates whether the index is clustered. See <see cref="IsClustered"/>.</param>
    /// <param name="isColumnstore">Indicates whether it is a columnstore index. See <see cref="IsColumnstore"/>.</param>
    [SetsRequiredMembers]
    public DmSqlServerIndex(
        string? schemaName,
        string tableName,
        string indexName,
        DmOrderedColumn[] columns,
        bool isUnique = false,
        bool isClustered = false,
        bool isColumnstore = false
    )
        : base(schemaName, tableName, indexName, columns, isUnique)
    {
        IsClustered = isClustered;
        IsColumnstore = isColumnstore;
    }

    /// <inheritdoc/>
    public override DbProviderType? ProviderType => DbProviderType.SqlServer;

    /// <summary>
    /// Gets or sets a value indicating whether the table itself is stored in the order of the index. A table can have only one
    /// clustered index.
    /// </summary>
    /// <remarks>
    /// SQL Server makes the primary key clustered. When DapperMatic creates a table with a clustered index, it makes the primary key
    /// nonclustered instead. On a table that exists, drop the clustered primary key first.
    /// </remarks>
    public bool IsClustered { get; set; }

    /// <summary>
    /// Gets or sets a value indicating whether the index stores the data by column instead of by row, for reports that read many
    /// rows.
    /// </summary>
    /// <remarks>
    /// A clustered columnstore index always has every column. Its keys are the order of the data, which needs SQL Server 2022 or
    /// later, and can be left out.
    /// </remarks>
    public bool IsColumnstore { get; set; }

    /// <summary>
    /// Gets or sets how full SQL Server makes the pages of the index, in percent. 0 means the default, which is 100.
    /// </summary>
    public int FillFactor { get; set; }

    /// <summary>
    /// Gets or sets how SQL Server compresses the data of the index.
    /// </summary>
    public DmSqlServerCompression Compression { get; set; }

    /// <summary>
    /// Gets or sets a value indicating whether SQL Server leaves out a new row with a value that a unique index has already,
    /// instead of refusing the whole statement.
    /// </summary>
    public bool IgnoreDuplicateKeys { get; set; }

    /// <inheritdoc/>
    public override IEnumerable<KeyValuePair<string, string>> GetFeatures()
    {
        if (IsClustered)
        {
            yield return new("clustered", "yes");
        }

        if (IsColumnstore)
        {
            yield return new("columnstore", "yes");
        }

        if (FillFactor != 0 && FillFactor != 100)
        {
            yield return new("fill factor", FillFactor.ToString(CultureInfo.InvariantCulture));
        }

        if (Compression != DmSqlServerCompression.Default)
        {
            yield return new("compression", Compression.ToString());
        }

        if (IgnoreDuplicateKeys)
        {
            yield return new("ignore duplicate keys", "yes");
        }
    }
}

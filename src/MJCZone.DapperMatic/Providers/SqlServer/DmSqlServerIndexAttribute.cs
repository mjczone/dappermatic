using MJCZone.DapperMatic.Models;

namespace MJCZone.DapperMatic.DataAnnotations;

/// <summary>
/// Declares an index with what only SQL Server supports. The other databases ignore it.
/// </summary>
/// <remarks>
/// On SQL Server, it takes the place of a <see cref="DmIndexAttribute"/> with the same name. So a model can have an ordinary index
/// for every database, and another one for SQL Server.
/// </remarks>
/// <example>
/// <code>
/// [DmSqlServerIndex(columnNames: ["created_at"], indexName: "ix_events_created_at", IsClustered = true)]
/// public class Event { }
/// </code>
/// </example>
[AttributeUsage(AttributeTargets.Property | AttributeTargets.Class, AllowMultiple = true, Inherited = false)]
public sealed class DmSqlServerIndexAttribute : DmIndexAttribute
{
    /// <summary>
    /// Initializes a new instance of the <see cref="DmSqlServerIndexAttribute"/> class.
    /// </summary>
    /// <param name="isUnique">A value indicating whether the index is unique.</param>
    /// <param name="columnNames">
    /// The columns of the index. Required when applied to a class, except for a clustered columnstore index. Not used when applied
    /// to a property.
    /// </param>
    /// <param name="indexName">The name of the index.</param>
    public DmSqlServerIndexAttribute(bool isUnique = false, string[]? columnNames = null, string? indexName = null)
        : base(isUnique, columnNames, indexName) { }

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
    internal override bool CanBeWithoutColumns => IsClustered && IsColumnstore;

    /// <inheritdoc/>
    protected override DmIndex CreateIndex(
        string? schemaName,
        string tableName,
        string indexName,
        DmOrderedColumn[] keys
    ) =>
        new DmSqlServerIndex(schemaName, tableName, indexName, keys, IsUnique, IsClustered, IsColumnstore)
        {
            FillFactor = FillFactor,
            Compression = Compression,
            IgnoreDuplicateKeys = IgnoreDuplicateKeys,
        };
}

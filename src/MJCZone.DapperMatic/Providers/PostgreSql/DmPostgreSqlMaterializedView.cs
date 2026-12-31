using System.Diagnostics.CodeAnalysis;

namespace MJCZone.DapperMatic.Models;

/// <summary>
/// Represents a materialized view of PostgreSQL: a query whose result is stored, until it is refreshed.
/// </summary>
/// <remarks>Create and refresh it with <c>db.PostgreSql()</c>.</remarks>
[Serializable]
public class DmPostgreSqlMaterializedView : DmProviderObject
{
    /// <summary>
    /// Initializes a new instance of the <see cref="DmPostgreSqlMaterializedView"/> class.
    /// Used for deserialization.
    /// </summary>
    public DmPostgreSqlMaterializedView() { }

    /// <summary>
    /// Initializes a new instance of the <see cref="DmPostgreSqlMaterializedView"/> class.
    /// </summary>
    /// <param name="schemaName">The schema of the view, or null for the default schema.</param>
    /// <param name="viewName">The name of the view.</param>
    /// <param name="definition">The query. <c>{schema}</c> stands for the schema of the view.</param>
    /// <param name="indexes">The indexes. A refresh with <c>CONCURRENTLY</c> needs a unique one.</param>
    /// <param name="isPopulated">Whether the view gets its rows when it is created. Without them, it cannot be queried before a refresh.</param>
    /// <param name="options">The storage options, such as <c>fillfactor=70</c>.</param>
    [SetsRequiredMembers]
    public DmPostgreSqlMaterializedView(
        string? schemaName,
        string viewName,
        string definition,
        IEnumerable<DmIndex>? indexes = null,
        bool isPopulated = true,
        IEnumerable<string>? options = null
    )
    {
        SchemaName = schemaName;
        ViewName = viewName;
        Definition = definition;
        Indexes = [.. indexes ?? []];
        IsPopulated = isPopulated;
        Options = [.. options ?? []];
    }

    /// <inheritdoc/>
    public override DbProviderType ProviderType => DbProviderType.PostgreSql;

    /// <inheritdoc/>
    public override string Kind => "materialized view";

    /// <inheritdoc/>
    public override string Name => ViewName;

    /// <summary>
    /// Gets or sets the name of the view.
    /// </summary>
    public required string ViewName { get; set; }

    /// <summary>
    /// Gets or sets the query. <c>{schema}</c> stands for the schema of the view.
    /// </summary>
    public required string Definition { get; set; }

    /// <summary>
    /// Gets or sets the indexes. Their schema and table name do not matter.
    /// </summary>
    public List<DmIndex> Indexes { get; set; } = [];

    /// <summary>
    /// Gets or sets a value indicating whether the view has rows. Without them, it cannot be queried before a refresh.
    /// </summary>
    public bool IsPopulated { get; set; } = true;

    /// <summary>
    /// Gets or sets the storage options, such as <c>fillfactor=70</c>.
    /// </summary>
    public List<string> Options { get; set; } = [];

    /// <summary>
    /// Gets or sets what the view in the database has that this model cannot describe, or null.
    /// </summary>
    internal string? OtherFeatures { get; set; }

    /// <inheritdoc/>
    public override IEnumerable<KeyValuePair<string, string?>> GetFacets() =>
        [
            new("definition", Definition),
            new("populated", IsPopulated ? "1" : "0"),
            .. Options.Select(o => new KeyValuePair<string, string?>("option", o)),
            .. Indexes.Select(i => new KeyValuePair<string, string?>($"index {i.IndexName}", i.ToString())),
        ];

    /// <summary>
    /// Copies the view, with indexes that belong to it.
    /// </summary>
    /// <param name="schemaName">The schema of the copy.</param>
    /// <param name="viewName">The name of the copy.</param>
    /// <returns>The copy.</returns>
    internal DmPostgreSqlMaterializedView WithName(string? schemaName, string viewName)
    {
        var copy = (DmPostgreSqlMaterializedView)MemberwiseClone();
        copy.SchemaName = schemaName;
        copy.ViewName = viewName;
        copy.Indexes =
        [
            .. Indexes.Select(i =>
            {
                var index = i.With(i.Columns, i.IncludedColumns, i.Condition);
                index.SchemaName = schemaName;
                index.TableName = viewName;
                index.OtherFeatures = i.OtherFeatures;
                return index;
            }),
        ];
        return copy;
    }
}

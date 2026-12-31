namespace MJCZone.DapperMatic.Providers.PostgreSql;

/// <summary>
/// What the catalog says about a materialized view.
/// </summary>
internal sealed class PostgreSqlMaterializedViewRow
{
    /// <summary>
    /// Gets or sets the schema.
    /// </summary>
    public string SchemaName { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets the name.
    /// </summary>
    public string ViewName { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets the query, as PostgreSQL writes it.
    /// </summary>
    public string Definition { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets a value indicating whether the view has rows.
    /// </summary>
    public bool IsPopulated { get; set; }

    /// <summary>
    /// Gets or sets the storage options, separated by commas, or null.
    /// </summary>
    public string? Options { get; set; }

    /// <summary>
    /// Gets or sets what the model cannot describe, or null.
    /// </summary>
    public string? OtherFeatures { get; set; }
}

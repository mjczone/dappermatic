using MJCZone.DapperMatic.Models;

namespace MJCZone.DapperMatic.DataAnnotations;

/// <summary>
/// Describes a materialized view of PostgreSQL: a query whose result is stored, until it is refreshed. Add indexes to it with
/// <see cref="DmIndexAttribute"/> or <see cref="DmPostgreSqlIndexAttribute"/> on the same class.
/// </summary>
/// <example>
/// [DmPostgreSqlMaterializedView("SELECT user_id, count(*) AS total FROM {schema}.orders GROUP BY user_id", viewName: "order_totals")]
/// [DmIndex(isUnique: true, columnNames: ["user_id"])]
/// public class OrderTotal { }
/// </example>
public sealed class DmPostgreSqlMaterializedViewAttribute : DmProviderObjectAttribute
{
    /// <summary>
    /// Initializes a new instance of the <see cref="DmPostgreSqlMaterializedViewAttribute"/> class.
    /// </summary>
    /// <param name="definition">The query. <c>{schema}</c> stands for the schema of the view.</param>
    /// <param name="schemaName">The schema of the view.</param>
    /// <param name="viewName">The name of the view, or null for the name of the class.</param>
    /// <param name="isPopulated">Whether the view gets its rows when it is created. Without them, it cannot be queried before a refresh.</param>
    /// <param name="options">The storage options, such as <c>fillfactor=70</c>.</param>
    public DmPostgreSqlMaterializedViewAttribute(
        string definition,
        string? schemaName = null,
        string? viewName = null,
        bool isPopulated = true,
        string[]? options = null
    )
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(definition);
        Definition = definition;
        SchemaName = schemaName;
        ViewName = viewName;
        IsPopulated = isPopulated;
        Options = options ?? [];
    }

    /// <summary>
    /// Gets the query.
    /// </summary>
    public string Definition { get; }

    /// <summary>
    /// Gets the schema of the view.
    /// </summary>
    public string? SchemaName { get; }

    /// <summary>
    /// Gets the name of the view, or null for the name of the class.
    /// </summary>
    public string? ViewName { get; }

    /// <summary>
    /// Gets a value indicating whether the view gets its rows when it is created.
    /// </summary>
    public bool IsPopulated { get; }

    /// <summary>
    /// Gets the storage options.
    /// </summary>
    public string[] Options { get; }

    /// <inheritdoc/>
    public override DmProviderObject ToObject(Type type) => DmPostgreSqlMaterializedViewFactory.GetRequiredMaterializedView(type);
}

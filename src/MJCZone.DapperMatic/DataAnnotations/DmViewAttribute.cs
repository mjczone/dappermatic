namespace MJCZone.DapperMatic.DataAnnotations;

/// <summary>
/// Attribute to define a database view.
/// </summary>
/// <example>
/// [DmView("SELECT id, email FROM {schema}.users WHERE is_active = 1", schemaName: "app", viewName: "active_users")]
/// public class ActiveUser { }
/// </example>
[AttributeUsage(AttributeTargets.Class, AllowMultiple = false, Inherited = false)]
public sealed class DmViewAttribute : Attribute
{
    /// <summary>
    /// Initializes a new instance of the <see cref="DmViewAttribute"/> class.
    /// </summary>
    /// <param name="definition">The SELECT statement of the view. <c>{schema}</c> stands for the schema of the view.</param>
    /// <param name="schemaName">The schema name.</param>
    /// <param name="viewName">The view name.</param>
    /// <exception cref="ArgumentException">Thrown when <paramref name="definition"/> is null or whitespace.</exception>
    public DmViewAttribute(string definition, string? schemaName = null, string? viewName = null)
    {
        if (string.IsNullOrWhiteSpace(definition))
        {
            throw new ArgumentException("Definition is required", nameof(definition));
        }

        Definition = definition;
        SchemaName = schemaName;
        ViewName = viewName;
    }

    /// <summary>
    /// Gets the schema name.
    /// </summary>
    public string? SchemaName { get; }

    /// <summary>
    /// Gets the view name.
    /// </summary>
    public string? ViewName { get; }

    /// <summary>
    /// Gets the SQL definition for the view.
    /// </summary>
    public string Definition { get; }
}

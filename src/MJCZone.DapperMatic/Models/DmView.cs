using System.Diagnostics.CodeAnalysis;

namespace MJCZone.DapperMatic.Models;

/// <summary>
/// Represents a view in a database.
/// </summary>
[Serializable]
public class DmView
{
    private string _definition = string.Empty;

    private Func<DbProviderType, string>? _definitionFunc;

    /// <summary>
    /// Initializes a new instance of the <see cref="DmView"/> class.
    /// Used for deserialization.
    /// </summary>
    public DmView() { }

    /// <summary>
    /// Initializes a new instance of the <see cref="DmView"/> class.
    /// </summary>
    /// <param name="schemaName">The schema name of the view.</param>
    /// <param name="viewName">The name of the view.</param>
    /// <param name="definition">The definition of the view.</param>
    [SetsRequiredMembers]
    public DmView(string? schemaName, string viewName, string definition)
    {
        SchemaName = schemaName;
        ViewName = viewName;
        Definition = definition;
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="DmView"/> class, with a definition for each database.
    /// </summary>
    /// <param name="schemaName">The schema name of the view.</param>
    /// <param name="viewName">The name of the view.</param>
    /// <param name="definitionFunc">The function that returns the definition for a database.</param>
    [SetsRequiredMembers]
    public DmView(string? schemaName, string viewName, Func<DbProviderType, string> definitionFunc)
    {
        ArgumentNullException.ThrowIfNull(definitionFunc);
        SchemaName = schemaName;
        ViewName = viewName;
        Definition = string.Empty;
        DefinitionFunc = definitionFunc;
    }

    /// <summary>
    /// Gets or sets the schema name of the view.
    /// </summary>
    public string? SchemaName { get; set; }

    /// <summary>
    /// Gets or sets the name of the view.
    /// </summary>
    public required string ViewName { get; set; }

    /// <summary>
    /// Gets or sets the definition of the view: its SELECT statement. <c>{schema}</c> stands for the schema of the view.
    /// </summary>
    /// <remarks>Setting this property to a text clears <see cref="DefinitionFunc"/>.</remarks>
    [SuppressMessage(
        "Microsoft.Design",
        "CA1721:PropertyNamesShouldNotMatchGetMethods",
        Justification = "The property has the definition for every database, and the method has the one for a single database."
    )]
    public required string Definition
    {
        get => _definition;
        set
        {
            _definition = value;
            if (!string.IsNullOrEmpty(value))
            {
                _definitionFunc = null;
            }
        }
    }

    /// <summary>
    /// Gets or sets the function that returns the definition for each database.
    /// </summary>
    /// <remarks>Setting this property to a function clears <see cref="Definition"/>.</remarks>
    public Func<DbProviderType, string>? DefinitionFunc
    {
        get => _definitionFunc;
        set
        {
            _definitionFunc = value;
            if (value is not null)
            {
                _definition = string.Empty;
            }
        }
    }

    /// <summary>
    /// Gets the definition for a database.
    /// </summary>
    /// <param name="providerType">The database.</param>
    /// <returns>The result of <see cref="DefinitionFunc"/> if it is set, otherwise <see cref="Definition"/>.</returns>
    public string GetDefinition(DbProviderType providerType) => _definitionFunc?.Invoke(providerType) ?? _definition;
}

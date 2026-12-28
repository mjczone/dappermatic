namespace MJCZone.DapperMatic.Models;

/// <summary>
/// An element that the model declares as dropped and the database still has, or that cannot outlive a dropped column.
/// </summary>
public sealed class DmSchemaDrop
{
    /// <summary>
    /// Initializes a new instance of the <see cref="DmSchemaDrop"/> class.
    /// </summary>
    /// <param name="elementType">The kind of element.</param>
    /// <param name="name">The element's name in the database.</param>
    /// <param name="usedColumn">The dropped column that this index or constraint uses, or null when the element itself is declared.</param>
    public DmSchemaDrop(DmSchemaElementType elementType, string name, string? usedColumn = null)
    {
        ElementType = elementType;
        Name = name;
        UsedColumn = usedColumn;
    }

    /// <summary>
    /// Gets the kind of element.
    /// </summary>
    public DmSchemaElementType ElementType { get; }

    /// <summary>
    /// Gets the element's name in the database.
    /// </summary>
    public string Name { get; }

    /// <summary>
    /// Gets the dropped column that this index or constraint uses, and is dropped with, or null when the element itself
    /// is declared as dropped.
    /// </summary>
    public string? UsedColumn { get; }

    /// <summary>
    /// Returns a description of the drop.
    /// </summary>
    /// <returns>A description of the drop.</returns>
    public override string ToString() =>
        UsedColumn is null ? $"{ElementType} '{Name}'" : $"{ElementType} '{Name}' (used column '{UsedColumn}')";
}

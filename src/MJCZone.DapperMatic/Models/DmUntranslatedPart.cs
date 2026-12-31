namespace MJCZone.DapperMatic.Models;

/// <summary>
/// A part of a table that <see cref="DmTableExtensions.TranslateTo"/> could not translate.
/// </summary>
public sealed class DmUntranslatedPart
{
    /// <summary>
    /// Initializes a new instance of the <see cref="DmUntranslatedPart"/> class.
    /// </summary>
    /// <param name="elementType">What the part is.</param>
    /// <param name="name">The name of the part.</param>
    /// <param name="sql">The original SQL, or null when the part has none.</param>
    /// <param name="reason">Why DapperMatic did not translate it.</param>
    /// <param name="isLeftOut">Whether the translated table does not have the part at all.</param>
    public DmUntranslatedPart(DmSchemaElementType elementType, string name, string? sql, string reason, bool isLeftOut)
    {
        ElementType = elementType;
        Name = name;
        Sql = sql;
        Reason = reason;
        IsLeftOut = isLeftOut;
    }

    /// <summary>
    /// Gets what the part is.
    /// </summary>
    public DmSchemaElementType ElementType { get; }

    /// <summary>
    /// Gets the name of the part. For a default, this is the name of its column.
    /// </summary>
    public string Name { get; }

    /// <summary>
    /// Gets the original SQL, or null when the part has none.
    /// </summary>
    public string? Sql { get; }

    /// <summary>
    /// Gets why DapperMatic did not translate it.
    /// </summary>
    public string Reason { get; }

    /// <summary>
    /// Gets a value indicating whether the translated table does not have the part at all. Otherwise it has the part, but not
    /// exactly as it was.
    /// </summary>
    public bool IsLeftOut { get; }

    /// <inheritdoc/>
    public override string ToString() =>
        $"{ElementType} '{Name}' {(IsLeftOut ? "is left out" : "is changed")}: {Reason}{(Sql is null ? string.Empty : $" ({Sql})")}";
}

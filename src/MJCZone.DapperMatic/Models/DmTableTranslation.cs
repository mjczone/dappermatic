namespace MJCZone.DapperMatic.Models;

/// <summary>
/// A table that <see cref="DmTableExtensions.TranslateTo"/> translated for another kind of database.
/// </summary>
public sealed class DmTableTranslation
{
    /// <summary>
    /// Initializes a new instance of the <see cref="DmTableTranslation"/> class.
    /// </summary>
    /// <param name="table">The translated table.</param>
    /// <param name="notTranslated">What could not be translated.</param>
    public DmTableTranslation(DmTable table, IReadOnlyList<DmUntranslatedPart> notTranslated)
    {
        Table = table;
        NotTranslated = notTranslated;
    }

    /// <summary>
    /// Gets the translated table. It is a copy, so you can change it.
    /// </summary>
    public DmTable Table { get; }

    /// <summary>
    /// Gets what DapperMatic could not translate. The translated table does not have these parts, or has them in another form.
    /// </summary>
    public IReadOnlyList<DmUntranslatedPart> NotTranslated { get; }
}

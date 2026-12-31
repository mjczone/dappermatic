namespace MJCZone.DapperMatic.Models;

/// <summary>
/// A column in the database that gets another collation, because the model declares another one.
/// </summary>
public sealed class DmCollationUpdate
{
    /// <summary>
    /// Initializes a new instance of the <see cref="DmCollationUpdate"/> class.
    /// </summary>
    /// <param name="columnName">The name of the column.</param>
    /// <param name="collation">The collation that the model declares.</param>
    /// <param name="existingCollation">The collation in the database before the change, or null if the column has none.</param>
    public DmCollationUpdate(string columnName, string collation, string? existingCollation)
    {
        ColumnName = columnName;
        Collation = collation;
        ExistingCollation = existingCollation;
    }

    /// <summary>
    /// Gets the name of the column.
    /// </summary>
    public string ColumnName { get; }

    /// <summary>
    /// Gets the collation that the model declares.
    /// </summary>
    public string Collation { get; }

    /// <summary>
    /// Gets the collation that the column has before the change, or null if its type has no collation.
    /// </summary>
    public string? ExistingCollation { get; }

    /// <summary>
    /// Returns a description of the change.
    /// </summary>
    /// <returns>A description of the change.</returns>
    public override string ToString() =>
        $"Column '{ColumnName}': collation {ExistingCollation ?? "(none)"} is now {Collation}";
}

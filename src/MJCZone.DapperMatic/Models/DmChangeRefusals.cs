namespace MJCZone.DapperMatic.Models;

/// <summary>
/// The changes to a table that its database is known to refuse. This class refuses nothing; a provider derives from it.
/// </summary>
/// <remarks>
/// Reconciliation tries a change and reports a refusal as blocked. A provider needs this class only for refusals that
/// also end the caller's transaction, because those must be found before the change is tried.
/// </remarks>
public class DmChangeRefusals
{
    /// <summary>
    /// Gets an instance that refuses nothing.
    /// </summary>
    public static DmChangeRefusals None { get; } = new();

    /// <summary>
    /// Returns why the database refuses to rename the table.
    /// </summary>
    /// <returns>The reason, or null when no reason is known.</returns>
    public virtual string? ForTableRename() => null;

    /// <summary>
    /// Returns why the database refuses to rename a column.
    /// </summary>
    /// <param name="columnName">The column's present name in the database.</param>
    /// <returns>The reason, or null when no reason is known.</returns>
    public virtual string? ForColumnRename(string columnName) => null;

    /// <summary>
    /// Returns why the database refuses to alter a column.
    /// </summary>
    /// <param name="columnName">The column's present name in the database.</param>
    /// <param name="alteration">The alteration.</param>
    /// <returns>The reason, or null when no reason is known.</returns>
    public virtual string? ForColumnAlteration(string columnName, DmColumnAlteration alteration) => null;

    /// <summary>
    /// Returns why the database refuses to drop a column.
    /// </summary>
    /// <param name="columnName">The column's present name in the database.</param>
    /// <param name="changedFirst">The generated columns that no longer use the column by then, because they are dropped or get another expression.</param>
    /// <returns>The reason, or null when no reason is known.</returns>
    public virtual string? ForColumnDrop(string columnName, IReadOnlyCollection<string>? changedFirst = null) => null;

    /// <summary>
    /// Returns why the database refuses to drop the table.
    /// </summary>
    /// <returns>The reason, or null when no reason is known.</returns>
    public virtual string? ForTableDrop() => null;

    /// <summary>
    /// Finds why the database would refuse another collation for a column.
    /// </summary>
    /// <param name="columnName">The name of the column in the database.</param>
    /// <returns>The reason, or null if none is known.</returns>
    public virtual string? ForCollation(string columnName) => null;
}
